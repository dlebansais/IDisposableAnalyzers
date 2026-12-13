namespace IDisposableAnalyzers;

using System.Linq;
using System.Threading;

using Gu.Roslyn.AnalyzerExtensions;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

internal static partial class Disposable
{
    internal static bool Ignores(ExpressionSyntax candidate, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        if (candidate.TryFirstAncestor(out TypeDeclarationSyntax? containingTypeDeclaration) &&
            semanticModel.TryGetNamedType(containingTypeDeclaration, cancellationToken, out var containingType))
        {
            using var recursion = Recursion.Borrow(containingType, semanticModel, cancellationToken);
            return Ignores(candidate, recursion);
        }

        // Top-level statements have no type declaration, they are members of the generated Program class.
        if (candidate.TryFirstAncestor(out GlobalStatementSyntax? globalStatement) &&
            semanticModel.GetEnclosingSymbol(globalStatement.SpanStart, cancellationToken)?.ContainingType is { } programType)
        {
            using var recursion = Recursion.Borrow(programType, semanticModel, cancellationToken);
            return Ignores(candidate, recursion);
        }

        return false;
    }

    private static bool Ignores(ExpressionSyntax candidate, Recursion recursion)
    {
        if (IsSetupOrCheckOfSubstitute(candidate, recursion))
        {
            return false;
        }

        using (var temp = Recursion.Borrow(recursion.ContainingType, recursion.SemanticModel, recursion.CancellationToken))
        {
            if (Disposes(candidate, temp))
            {
                return false;
            }
        }

        using (var temp = Recursion.Borrow(recursion.ContainingType, recursion.SemanticModel, recursion.CancellationToken))
        {
            if (Assigns(candidate, temp, out _))
            {
                return false;
            }
        }

        using (var temp = Recursion.Borrow(recursion.ContainingType, recursion.SemanticModel, recursion.CancellationToken))
        {
            if (Stores(candidate, temp, out _))
            {
                return false;
            }
        }

        using (var temp = Recursion.Borrow(recursion.ContainingType, recursion.SemanticModel, recursion.CancellationToken))
        {
            if (Returns(candidate, temp))
            {
                return false;
            }
        }

        return candidate switch
        {
            { Parent: AssignmentExpressionSyntax { Left: IdentifierNameSyntax { Identifier.ValueText: "_" } } }
                => true,
            { Parent: EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax { Identifier.ValueText: "_" } } }
                => true,
            { Parent: AwaitExpressionSyntax { Parent: ParenthesizedExpressionSyntax { } expression } }
                => Ignores(expression, recursion),
            { Parent: AwaitExpressionSyntax { Parent: ExpressionStatementSyntax _ } }
                => true,
            { Parent: AwaitExpressionSyntax { Parent: AnonymousFunctionExpressionSyntax lambda } }
                when DiscardsAwaitedValue(lambda, recursion)
                => true,
            { Parent: AnonymousFunctionExpressionSyntax lambda }
                => DiscardsValue(lambda, recursion),
            { Parent: StatementSyntax _ }
                => true,
            { Parent: ArrowExpressionClauseSyntax arrow }
                when DiscardsValue(arrow)
                => true,
            { }
                when Identity(candidate, recursion) is { } id &&
                     !Ignores(id, recursion)
                => false,
            { Parent: ArgumentSyntax { Parent: TupleExpressionSyntax tuple } }
                => Ignores(tuple, recursion),
            { Parent: ArgumentSyntax argument }
                when WhenAllWithResult(argument, recursion) is { } whenAll
                => IgnoresTaskValue(whenAll, recursion),
            { Parent: ArgumentSyntax argument }
                when recursion.Target(argument) is { } target
                => Ignores(target, recursion),
            { }
                when recursion.Operand(candidate) is { } operand
                => Ignores(operand, recursion),
            { }
                when IsReceiverAcquiredByExtension(candidate, recursion)
                => false,
            { }
                when Continuation(candidate, recursion) is { } continuation
                => IsIgnoredByContinuation(continuation, recursion),
            { Parent: MemberAccessExpressionSyntax _ }
                => WrappedAndIgnored(),
            { Parent: ConditionalAccessExpressionSyntax _ }
                => WrappedAndIgnored(),
            { Parent: InitializerExpressionSyntax { Parent: ExpressionSyntax creation } }
                => Ignores(creation, recursion),
            { Parent: CollectionElementSyntax { Parent: CollectionExpressionSyntax collectionExpression } }
                => Ignores(Identity(collectionExpression, recursion) ?? collectionExpression, recursion),
            _ => false,
        };

        bool WrappedAndIgnored()
        {
            if (DisposedByReturnValue(candidate, recursion, out var returnValue) &&
                !Ignores(returnValue, recursion))
            {
                return false;
            }

            return true;
        }
    }

    // The receiver of an extension method is its first parameter, which may acquire ownership.
    private static bool IsReceiverAcquiredByExtension(ExpressionSyntax candidate, Recursion recursion)
    {
        return InvocationOn(candidate) is { } invocation &&
               recursion.SemanticModel.TryGetSymbol(invocation, recursion.CancellationToken, out var method) &&
               OwnershipTransfer.Receiver(method) is { } receiver &&
               (OwnershipTransfer.IsTransferred(receiver, recursion.SemanticModel.Compilation) ||
                IsAcquiredThroughFlag(invocation, recursion));
    }

    // The method acquires ownership through a flag such as closeAfterWrite or ownsStream, and has no disposable result that would dispose the argument later.
    private static bool IsAcquiredThroughFlag(InvocationExpressionSyntax invocation, Recursion recursion)
    {
        return OwnershipFlag(invocation, recursion) is true &&
               recursion.SemanticModel.TryGetSymbol(invocation, recursion.CancellationToken, out var method) &&
               !IsDisposable(Awaited(method.ReturnType));

        bool IsDisposable(ITypeSymbol type)
        {
            return type != KnownSymbols.Task &&
                   (Disposable.IsAssignableFrom(type, recursion.SemanticModel.Compilation) ||
                    type.IsAssignableTo(KnownSymbols.IAsyncDisposable, recursion.SemanticModel.Compilation));
        }

        static ITypeSymbol Awaited(ITypeSymbol type)
        {
            if (type is INamedTypeSymbol { TypeArguments: { Length: 1 } typeArguments } &&
                (type == KnownSymbols.TaskOfT || type == KnownSymbols.ValueTaskOfT))
            {
                return typeArguments[0];
            }

            return type;
        }
    }

    // The invocation x.M() or x?.M() of which the candidate x is the receiver.
    private static InvocationExpressionSyntax? InvocationOn(ExpressionSyntax candidate)
    {
        return candidate.Parent switch
        {
            MemberAccessExpressionSyntax { Parent: InvocationExpressionSyntax invocation } memberAccess
                when memberAccess.Expression == candidate
                => invocation,

            // The binding of the receiver is the first one, before those of a nested ?. in an argument, as in x?.M(y?.N()).
            ConditionalAccessExpressionSyntax conditionalAccess
                when conditionalAccess.Expression == candidate &&
                     conditionalAccess.WhenNotNull.DescendantNodesAndSelf().FirstOrDefault(x => x is MemberBindingExpressionSyntax or ElementBindingExpressionSyntax) is MemberBindingExpressionSyntax { Parent: InvocationExpressionSyntax invocation }
                => invocation,
            _ => null,
        };
    }

    // An indexer has no method to call: the parameter that receives an argument is a parameter of the indexer.
    private static bool IsAcquiredByIndexer(ExpressionSyntax candidate, Recursion recursion)
    {
        return candidate is { Parent: ArgumentSyntax { Parent: BracketedArgumentListSyntax { Parent: ElementAccessExpressionSyntax or ElementBindingExpressionSyntax } } argument } &&
               recursion.SemanticModel.SemanticModelFor(argument)?.GetOperation(argument, recursion.CancellationToken) is IArgumentOperation { Parameter: { } parameter } &&
               OwnershipTransfer.IsTransferred(parameter, recursion.SemanticModel.Compilation);
    }

    private static bool Ignores(Target<ArgumentSyntax, IParameterSymbol, SyntaxNode> target, Recursion recursion)
    {
        if (target.Symbol.Type.MetadataName is "TestDelegate" or "AsyncTestDelegate" ||
            IsNUnitAssertDelegate(target.Symbol))
        {
            return false;
        }

        if (target.Source is { Parent: ArgumentListSyntax { Parent: ExpressionSyntax { Parent: { } } parentExpression } })
        {
            if (parentExpression is InvocationExpressionSyntax invocation &&
                IsAcquiredThroughFlag(invocation, recursion))
            {
                return false;
            }

            if (target.Declaration is null)
            {
                // The method acquires ownership of the argument, whether its result is used or not.
                // So does the constructor of a type that is not disposable; a disposable instance must be disposed, with the argument it acquired.
                if ((parentExpression is InvocationExpressionSyntax ||
                     (parentExpression is BaseObjectCreationExpressionSyntax &&
                      !Disposable.IsAssignableFrom(target.Symbol.ContainingType, recursion.SemanticModel.Compilation) &&
                      !target.Symbol.ContainingType.IsAssignableTo(KnownSymbols.IAsyncDisposable, recursion.SemanticModel.Compilation))) &&
                    OwnershipTransfer.IsTransferred(target.Symbol, recursion.SemanticModel.Compilation))
                {
                    return false;
                }

                if (!Ignores(parentExpression, recursion))
                {
                    return !DisposedByReturnValue(target, recursion, out _) &&
                           (!AccessibleInReturnValue(target, recursion, out _) ||
                            IsLeftInKeyValuePair(parentExpression, recursion));
                }

                return true;
            }

            return IsLeftToCaller(target, recursion) ||
                   IgnoresParameter(target.Symbol, target.Declaration, target.Source, parentExpression, recursion);
        }

        // The instance under construction receives the arguments of a constructor initializer or of a primary constructor base type.
        if (target is { Source.Parent: ArgumentListSyntax { Parent: ConstructorInitializerSyntax or PrimaryConstructorBaseTypeSyntax } argumentList, Symbol.ContainingSymbol: IMethodSymbol constructor })
        {
            if (target.Declaration is null)
            {
                return !DisposedByConstructedInstance(target, constructor, argumentList, recursion);
            }

            return IsLeftToCaller(target, recursion) ||
                   IgnoresParameter(target.Symbol, target.Declaration, target.Source, parentExpression: null, recursion);
        }

        return false;
    }

    // The local that holds a created KeyValuePair is only used to read from the pair or from its value, so nothing gets the value.
    private static bool IsLeftInKeyValuePair(ExpressionSyntax creation, Recursion recursion)
    {
        if (creation.Parent is EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax declarator } &&
            recursion.SemanticModel.GetTypeInfoSafe(creation, recursion.CancellationToken).Type is { MetadataName: "KeyValuePair`2" } &&
            recursion.SemanticModel.TryGetSymbol(declarator, recursion.CancellationToken, out ILocalSymbol? local))
        {
            using var walker = UsagesWalker.Borrow(new LocalOrParameter(local), recursion.SemanticModel, recursion.CancellationToken);
            return walker.Usages.All(x => IsOnlyRead(x));
        }

        return false;

        bool IsOnlyRead(ExpressionSyntax usage)
        {
            if (usage.Parent is not MemberAccessExpressionSyntax access)
            {
                return false;
            }

            return access.Name.Identifier.ValueText switch
            {
                "Key" => true,
                "Value" => access.Parent is MemberAccessExpressionSyntax or ConditionalAccessExpressionSyntax &&
                           !Disposes(access, Restart(recursion)) &&
                           !IsHandedOff(access, recursion),
                _ => false,
            };
        }
    }

    // A flag such as leaveOpen tells that the constructor or method does not acquire ownership, and the caller has no access to the value through the result or the instance.
    private static bool IsLeftToCaller(Target<ArgumentSyntax, IParameterSymbol, SyntaxNode> target, Recursion recursion)
    {
        if (target is not { Source.Parent: ArgumentListSyntax argumentList, Symbol.ContainingSymbol: IMethodSymbol method, Declaration: { } declaration } ||
            OwnershipFlag(method, argumentList, recursion) is not false ||
            OwnershipTransfer.IsTransferred(target.Symbol, declaration, recursion.SemanticModel, recursion.CancellationToken) ||
            AccessibleInReturnValue(target, recursion, out _))
        {
            return false;
        }

        using var walker = UsagesWalker.Borrow(target.Symbol, declaration, recursion.SemanticModel, recursion.CancellationToken);
        return !walker.Usages.Any(x => IsReturned(x) || IsAssignedToAccessible(x));

        bool IsReturned(ExpressionSyntax usage)
        {
            using var temp = Recursion.Borrow(recursion.ContainingType, recursion.SemanticModel, recursion.CancellationToken);
            return Returns(usage, temp);
        }

        bool IsAssignedToAccessible(ExpressionSyntax usage)
        {
            using var temp = Recursion.Borrow(recursion.ContainingType, recursion.SemanticModel, recursion.CancellationToken);
            return Assigns(usage, temp, out var member) &&
                   recursion.SemanticModel.SemanticModelFor(target.Source)?.IsAccessible(target.Source.SpanStart, member.Symbol) == true;
        }
    }

    // A user-defined operator receives an operand as a parameter.
    // The value that holds what the operator stores is the result of a binary operator, or the left side of a compound assignment.
    private static bool Ignores(Target<ExpressionSyntax, IParameterSymbol, SyntaxNode> operand, Recursion recursion)
    {
        return operand.Source.Parent switch
        {
            _ when operand.Declaration is null
                => false,
            AssignmentExpressionSyntax { Left: { } left }
                => IgnoresParameter(operand.Symbol, operand.Declaration, operand.Source, left, recursion),
            BinaryExpressionSyntax binary
                => IgnoresParameter(operand.Symbol, operand.Declaration, operand.Source, binary, recursion),
            CastExpressionSyntax cast
                => IgnoresParameter(operand.Symbol, operand.Declaration, operand.Source, cast, recursion),
            _ => false,
        };
    }

    // A null parentExpression is the instance under construction, which is not ignored.
    private static bool IgnoresParameter(IParameterSymbol parameter, SyntaxNode declaration, SyntaxNode source, ExpressionSyntax? parentExpression, Recursion recursion)
    {
        // The configuration declares that the method takes ownership of the argument.
        if (OwnershipTransfer.IsTransferred(parameter, declaration, recursion.SemanticModel, recursion.CancellationToken))
        {
            return false;
        }

        if (InitializesPositionalProperty(parameter, recursion.CancellationToken, out var positionalProperty) &&
            !IgnoresAssigned(positionalProperty))
        {
            return false;
        }

        using var walker = UsagesWalker.Borrow(parameter, declaration, recursion.SemanticModel, recursion.CancellationToken);
        if (walker.Usages.Count == 0)
        {
            return true;
        }

        return walker.Usages.All(x => IsIgnored(x));

        bool IsIgnored(IdentifierNameSyntax candidate)
        {
            switch (candidate.Parent?.Kind())
            {
                case SyntaxKind.NotEqualsExpression:
                    return true;
                case SyntaxKind.Argument:
                    // A parameter passed to a creation that the method returns, such as `=> new Wrapper(stream)`, is ignored when the result of the call is.
                    if (parentExpression is not null &&
                        IsWrappedInReturnValue((ArgumentSyntax)candidate.Parent))
                    {
                        return Ignores(parentExpression, recursion);
                    }

                    // Stopping analysis here assuming it is handled
                    return false;
            }

            if (AssignedMember(candidate) is { } assignedMember)
            {
                return IgnoresAssigned(assignedMember);
            }

            if (candidate.Parent is EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax variableDeclarator })
            {
                return Ignores(variableDeclarator, recursion);
            }

            // A parameter that the method returns, such as the receiver of a fluent method, is ignored when the result of the call is.
            if (parentExpression is not null &&
                IsReturned(candidate))
            {
                return Ignores(parentExpression, recursion);
            }

            if (Ignores(candidate, recursion))
            {
                return true;
            }

            return false;
        }

        bool IsWrappedInReturnValue(ArgumentSyntax argument)
        {
            using var temp = Recursion.Borrow(recursion.ContainingType, recursion.SemanticModel, recursion.CancellationToken);
            return temp.Target(argument) is { } target &&
                   DisposedByReturnValue(target, temp, out var creation) &&
                   Returns(creation, temp);
        }

        bool IsReturned(IdentifierNameSyntax candidate)
        {
            using var temp = Recursion.Borrow(recursion.ContainingType, recursion.SemanticModel, recursion.CancellationToken);
            return Returns(candidate, temp);
        }

        bool IgnoresAssigned(FieldOrProperty assignedMember)
        {
            if (DisposeMethod.FindFirst(assignedMember.ContainingType, recursion.SemanticModel.Compilation, Search.TopLevel) is { } disposeMethod &&
                DisposableMember.IsDisposed(assignedMember, disposeMethod, recursion.SemanticModel, recursion.CancellationToken))
            {
                return parentExpression is not null &&
                       Ignores(parentExpression, recursion);
            }

            // A derived type can dispose a member of its base type, for example through a property.
            if (parentExpression is null &&
                source.TryFirstAncestor(out TypeDeclarationSyntax? typeDeclaration) &&
                recursion.SemanticModel.SemanticModelFor(typeDeclaration)?.GetDeclaredSymbol(typeDeclaration, recursion.CancellationToken) is { } constructedType &&
                DisposableMember.IsDisposed(assignedMember, constructedType, recursion.SemanticModel, recursion.CancellationToken))
            {
                return false;
            }

            if (parentExpression is { Parent: { } parent } &&
                parent.IsEither(SyntaxKind.ArrowExpressionClause, SyntaxKind.ReturnStatement))
            {
                return true;
            }

            return !recursion.SemanticModel.IsAccessible(source.SpanStart, assignedMember.Symbol);
        }

        FieldOrProperty? AssignedMember(ExpressionSyntax candidate)
        {
            if (CollectionCopy(candidate, recursion) is { } copy)
            {
                return AssignedMember(copy);
            }

            if (candidate.Parent is AssignmentExpressionSyntax { Right: { } right, Left: { } left } &&
                right == candidate &&
                recursion.SemanticModel.TryGetSymbol(left, recursion.CancellationToken, out var assignedSymbol) &&
                FieldOrProperty.TryCreate(assignedSymbol, out var assignedMember))
            {
                return assignedMember;
            }

            // A field or property initializer can use a parameter of a primary constructor.
            if (InitializesMember(candidate, recursion, out var initializedMember))
            {
                return initializedMember;
            }

            return null;
        }
    }

    private static bool DiscardsValue(AnonymousFunctionExpressionSyntax lambda, Recursion recursion)
    {
        return !IsHandledByCallee(lambda, recursion) &&
               recursion.SemanticModel.GetTypeInfo(lambda, recursion.CancellationToken).ConvertedType is INamedTypeSymbol { DelegateInvokeMethod.ReturnsVoid: true };
    }

    // The awaited value of an async lambda is discarded when the delegate returns nothing, or a Task or ValueTask without a result.
    private static bool DiscardsAwaitedValue(AnonymousFunctionExpressionSyntax lambda, Recursion recursion)
    {
        return lambda.AsyncKeyword.IsKind(SyntaxKind.AsyncKeyword) &&
               !IsHandledByCallee(lambda, recursion) &&
               recursion.SemanticModel.GetTypeInfo(lambda, recursion.CancellationToken).ConvertedType is INamedTypeSymbol { DelegateInvokeMethod: { } invoke } &&
               (invoke.ReturnsVoid || invoke.ReturnType == KnownSymbols.Task || invoke.ReturnType == KnownSymbols.ValueTask);
    }

    // A lambda passed to a method without source, such as Disposable.Create(), is assumed to be handled by that method, as other arguments are.
    private static bool IsHandledByCallee(AnonymousFunctionExpressionSyntax lambda, Recursion recursion)
    {
        return lambda.Parent is ArgumentSyntax argument &&
               (recursion.Target(argument) is not { Declaration: { } } target ||
                target.Symbol.Type.MetadataName is "TestDelegate" or "AsyncTestDelegate" ||
                IsNUnitAssertDelegate(target.Symbol));
    }

    // NUnit 4.6 added overloads of Assert.Throws and Assert.ThrowsAsync that take System.Action and System.Func<Task> instead of TestDelegate and AsyncTestDelegate.
    private static bool IsNUnitAssertDelegate(IParameterSymbol parameter)
    {
        return parameter is { Type.TypeKind: TypeKind.Delegate, ContainingSymbol: IMethodSymbol { ContainingType: { } containingType } } &&
               containingType == KnownSymbols.NUnit.Assert;
    }

    private static bool Ignores(VariableDeclaratorSyntax declarator, Recursion recursion)
    {
        if (recursion.SemanticModel.TryGetSymbol(declarator, recursion.CancellationToken, out ILocalSymbol? local))
        {
            if (declarator.TryFirstAncestor<UsingStatementSyntax>(out _))
            {
                return false;
            }

            using var walker = UsagesWalker.Borrow(new LocalOrParameter(local), recursion.SemanticModel, recursion.CancellationToken);
            foreach (var usage in walker.Usages)
            {
                if (!Ignores(usage, recursion))
                {
                    return false;
                }
            }

            return true;
        }

        return false;
    }
}
