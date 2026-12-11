namespace IDisposableAnalyzers;

using System.Diagnostics.CodeAnalysis;
using System.Threading;

using Gu.Roslyn.AnalyzerExtensions;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

internal static partial class Disposable
{
    internal static bool DisposedByReturnValue(ArgumentSyntax candidate, SemanticModel semanticModel, CancellationToken cancellationToken, [NotNullWhen(true)] out ExpressionSyntax? creation)
    {
        if (candidate.TryFirstAncestor(out TypeDeclarationSyntax? containingTypeDeclaration) &&
            semanticModel.TryGetNamedType(containingTypeDeclaration, cancellationToken, out var containingType))
        {
            using var recursion = Recursion.Borrow(containingType, semanticModel, cancellationToken);
            if (recursion.Target(candidate) is { } target)
            {
                return DisposedByReturnValue(target, recursion, out creation);
            }
        }

        creation = null;
        return false;
    }

    // ReactiveUI 28 declares DisposeWith() and DisposeWith(Action), which return a new SingleDisposable that owns the receiver, unlike DisposeWith(container), which returns the receiver.
    private static bool WrapsReceiver(IMethodSymbol method)
        => method is { Name: "DisposeWith" } &&
           method.ReturnType == KnownSymbols.ReactiveUiSingleDisposable;

    private static bool WrapsReceiver(InvocationExpressionSyntax invocation, SemanticModel semanticModel, CancellationToken cancellationToken)
        => invocation.TryGetMethodName(out var name) &&
           name == "DisposeWith" &&
           semanticModel.TryGetSymbol(invocation, cancellationToken, out var method) &&
           WrapsReceiver(method);

    private static bool DisposedByReturnValue(ExpressionSyntax candidate, Recursion recursion, [NotNullWhen(true)] out ExpressionSyntax? creation)
    {
        switch (candidate)
        {
            case { Parent: MemberAccessExpressionSyntax { Parent: InvocationExpressionSyntax invocation } memberAccess }
                when memberAccess.Expression == candidate &&
                     WrapsReceiver(invocation, recursion.SemanticModel, recursion.CancellationToken):
                creation = invocation;
                return true;
            case { Parent: ArgumentSyntax argument }
                when recursion.Target(argument) is { } target:
                return DisposedByReturnValue(target, recursion, out creation);

            // A user-defined operator or conversion that wraps its operand, such as `=> new Wrapper(stream)`, gives it to its result.
            case { Parent: ExpressionSyntax parent and (BinaryExpressionSyntax or CastExpressionSyntax) }
                when recursion.Operand(candidate) is { } operand &&
                     DisposedByReturnValue(operand, recursion):
                creation = parent;
                return true;
            case { Parent: InitializerExpressionSyntax { Parent: BaseObjectCreationExpressionSyntax objectCreation } }
                when recursion.SemanticModel.TryGetType(objectCreation, recursion.CancellationToken, out var type) &&
                     type == KnownSymbols.CompositeDisposable:
                creation = objectCreation;
                return true;
            case { Parent: ExpressionElementSyntax { Parent: CollectionExpressionSyntax collectionExpression } }
                when recursion.SemanticModel.GetTypeInfoSafe(collectionExpression, recursion.CancellationToken).ConvertedType == KnownSymbols.CompositeDisposable:
                creation = collectionExpression;
                return true;
            case { Parent: InitializerExpressionSyntax { Parent: ExpressionSyntax arrayCreation and (ArrayCreationExpressionSyntax or ImplicitArrayCreationExpressionSyntax) } }
                when DisposedByReturnValue(arrayCreation, recursion, out creation):
                return true;
            case { Parent: ExpressionElementSyntax { Parent: CollectionExpressionSyntax collectionExpression } }
                when DisposedByReturnValue(collectionExpression, recursion, out creation):
                return true;
            case { Parent: ConditionalAccessExpressionSyntax conditional }
                when conditional.WhenNotNull == candidate &&
                     recursion.Target(candidate) is { } target &&
                     DisposedByReturnValue(target, recursion):
                creation = conditional;
                return true;
            case { }
                when Identity(candidate, recursion) is { } id:
                return DisposedByReturnValue(id, recursion, out creation);
            case { } expression
                 when recursion.Target(expression) is { } target &&
                      DisposedByReturnValue(target, recursion):
                creation = expression;
                return true;
            default:
                creation = null;
                return false;
        }
    }

    private static bool DisposedByReturnValue(Target<ArgumentSyntax, IParameterSymbol, SyntaxNode> target, Recursion recursion, [NotNullWhen(true)] out ExpressionSyntax? creation)
    {
        switch (target)
        {
            case { Symbol.ContainingSymbol: IMethodSymbol constructor, Source.Parent: ArgumentListSyntax { Parent: BaseObjectCreationExpressionSyntax objectCreation } argumentList }:
                if (DisposedByConstructedInstance(target, constructor, argumentList, recursion))
                {
                    creation = objectCreation;
                    return true;
                }

                break;
            case { Symbol.ContainingSymbol: IMethodSymbol method, Source.Parent: ArgumentListSyntax { Parent: InvocationExpressionSyntax invocation } }:
                if (method == KnownSymbols.Task.FromResult ||
                    method == KnownSymbols.ValueTask.FromResult ||
                    (target.Symbol.Ordinal == 0 && WrapsReceiver(method)))
                {
                    creation = invocation;
                    return true;
                }

                if (OwnershipFlag(method, invocation.ArgumentList) is { } owns)
                {
                    if (owns)
                    {
                        creation = invocation;
                        return true;
                    }

                    break;
                }

                if (OwnsByDefault(method, target.Symbol))
                {
                    creation = invocation;
                    return true;
                }

                if (Disposable.IsAssignableFrom(method.ReturnType, recursion.SemanticModel.Compilation) &&
                    DisposedByReturnValue(target, recursion))
                {
                    creation = invocation;
                    return true;
                }

                if (OwnershipTransfer.IsTransferred(target.Symbol, target.Declaration, recursion.SemanticModel, recursion.CancellationToken))
                {
                    creation = invocation;
                    return true;
                }

                break;

            // The receiver in the static form of a call to a method of an extension block declared in source: the parameter belongs to the block.
            case { Symbol.ContainingSymbol: INamedTypeSymbol { IsExtension: true }, Source.Parent: ArgumentListSyntax { Parent: InvocationExpressionSyntax invocation } }
                when OwnershipTransfer.IsTransferred(target.Symbol, target.Declaration, recursion.SemanticModel, recursion.CancellationToken):
                creation = invocation;
                return true;
        }

        creation = null;
        return false;
    }

    // The instance that receives the argument is the created object, or the instance under construction for a constructor initializer or a primary constructor base type.
    private static bool DisposedByConstructedInstance(Target<ArgumentSyntax, IParameterSymbol, SyntaxNode> target, IMethodSymbol constructor, ArgumentListSyntax argumentList, Recursion recursion)
    {
        if (constructor.ContainingType == KnownSymbols.SingleAssignmentDisposable ||
            constructor.ContainingType == KnownSymbols.RxDisposable ||
            constructor.ContainingType == KnownSymbols.CompositeDisposable)
        {
            return true;
        }

        if (!Disposable.IsAssignableFrom(target.Symbol.ContainingType, recursion.SemanticModel.Compilation) &&
            !target.Symbol.ContainingType.IsAssignableTo(KnownSymbols.IAsyncDisposable, recursion.SemanticModel.Compilation))
        {
            // Nothing disposes the instance later, but its constructor may acquire ownership of the argument, like any method.
            return OwnershipTransfer.IsTransferred(target.Symbol, recursion.SemanticModel.Compilation);
        }

        if (OwnershipFlag(constructor, argumentList) is { } owns)
        {
            return owns;
        }

        if (constructor.ContainingType == KnownSymbols.BinaryReader ||
            constructor.ContainingType == KnownSymbols.BinaryWriter ||
            constructor.ContainingType == KnownSymbols.StreamReader ||
            constructor.ContainingType == KnownSymbols.StreamWriter ||
            constructor.ContainingType == KnownSymbols.CryptoStream ||
            constructor.ContainingType == KnownSymbols.DeflateStream ||
            constructor.ContainingType == KnownSymbols.Attachment ||
            constructor.ContainingType == KnownSymbols.GZipStream ||
            constructor.ContainingType == KnownSymbols.BrotliStream ||
            constructor.ContainingType == KnownSymbols.ZLibStream ||
            constructor.ContainingType == KnownSymbols.ZipArchive ||
            constructor.ContainingType == KnownSymbols.BufferedStream ||
            constructor.ContainingType == KnownSymbols.StreamContent ||
            constructor.ContainingType == KnownSymbols.StreamMemoryBlockProvider ||
            constructor.ContainingType == KnownSymbols.ECDsaCng ||
            constructor.ContainingType == KnownSymbols.SslStream ||
            constructor.ContainingType == KnownSymbols.NegotiateStream)
        {
            return true;
        }

        if (target.Symbol.Type.IsAssignableTo(KnownSymbols.HttpMessageHandler, recursion.SemanticModel.Compilation) &&
            constructor.ContainingType.IsAssignableTo(KnownSymbols.HttpClient, recursion.SemanticModel.Compilation))
        {
            return true;
        }

        return DisposedByReturnValue(target, recursion) ||
               OwnershipTransfer.IsTransferred(target.Symbol, recursion.SemanticModel.Compilation);
    }

    // A flag of the .NET conventions decides whether the constructor or method acquires ownership of its disposable argument: null when there is no flag, false when its value is not a literal.
    private static bool? OwnershipFlag(IMethodSymbol method, ArgumentListSyntax argumentList)
    {
        foreach (var parameter in method.Parameters)
        {
            if (parameter.Type.SpecialType == SpecialType.System_Boolean &&
                IsOwnershipFlag(parameter.Name, out var ownsWhen))
            {
                return EffectiveValue(parameter, argumentList) == ownsWhen;
            }
        }

        return null;

        static bool? EffectiveValue(IParameterSymbol parameter, ArgumentListSyntax argumentList)
        {
            if (argumentList.TryFind(parameter, out var argument))
            {
                return argument.Expression switch
                {
                    LiteralExpressionSyntax { RawKind: (int)SyntaxKind.FalseLiteralExpression } => false,
                    LiteralExpressionSyntax { RawKind: (int)SyntaxKind.TrueLiteralExpression } => true,
                    _ => null,
                };
            }

            return parameter.HasExplicitDefaultValue ? parameter.ExplicitDefaultValue as bool? : null;
        }
    }

    private static bool IsOwnershipFlag(string name, out bool ownsWhen)
    {
        switch (name)
        {
            case "leaveOpen":
            case "leaveInnerStreamOpen":
                ownsWhen = false;
                return true;
            case "disposeHandler":
            case "ownsSocket":
            case "ownsWebSocket":
            case "ownsStream":
            case "closeAfterWrite":
                ownsWhen = true;
                return true;
            default:
                ownsWhen = false;
                return false;
        }
    }

    // The overloads without the flag: the writers of XmlDictionaryWriter and JsonReaderWriterFactory own their stream, and WebSocketStream.Create with a close timeout owns its WebSocket.
    private static bool OwnsByDefault(IMethodSymbol method, IParameterSymbol parameter)
    {
        if (method.ContainingType == KnownSymbols.XmlDictionaryWriter ||
            method.ContainingType == KnownSymbols.JsonReaderWriterFactory)
        {
            return method.Name.StartsWith("Create", System.StringComparison.Ordinal) &&
                   parameter.Type == KnownSymbols.Stream;
        }

        return method.ContainingType == KnownSymbols.WebSocketStream &&
               method.Name == "Create" &&
               method.Parameters.TryElementAt(2, out var closeTimeout) &&
               closeTimeout.Type == KnownSymbols.TimeSpan;
    }

    // AuthenticatedStream types such as SslStream and NegotiateStream name the parameter leaveInnerStreamOpen.
    private static bool TryFindLeaveOpenParameter(IMethodSymbol method, [NotNullWhen(true)] out IParameterSymbol? parameter)
        => method.TryFindParameter("leaveOpen", out parameter) ||
           method.TryFindParameter("leaveInnerStreamOpen", out parameter);

    private static bool DisposedByReturnValue<TSource, TSymbol, TNode>(Target<TSource, TSymbol, TNode> target, Recursion recursion)
        where TSource : SyntaxNode
        where TSymbol : ISymbol
        where TNode : SyntaxNode
    {
        switch (target.Symbol)
        {
            case IParameterSymbol { ContainingSymbol: IMethodSymbol method }
                when LeavesOpen(method) is { } leavesOpen:
                return !leavesOpen;
            case IMethodSymbol { ReturnsVoid: true }:
            case IMethodSymbol { ReturnType.MetadataName: "Task" }:
                return false;
            case IMethodSymbol { ReturnType: { } returnType, DeclaringSyntaxReferences.Length: 0 }:
                // we assume here, not sure it is the best assumption.
                return Disposable.IsAssignableFrom(returnType, recursion.SemanticModel.Compilation);
            case IMethodSymbol { IsExtensionMethod: true, ReducedFrom: { } reducedFrom }
                 when reducedFrom.Parameters.TryFirst(out var parameter):
                return DisposedByReturnValue(Target.Create(target.Source, parameter, target.Declaration), recursion);

            // The receiver of a member of an extension block is the parameter of the block, used in the body of the member.
            case IMethodSymbol { IsStatic: false, ContainingType.IsExtension: true } method
                when method.TryGetThisParameter(out var parameter):
                return DisposedByReturnValue(Target.Create(target.Source, parameter, target.Declaration), recursion);
            case IPropertySymbol { IsStatic: false, OriginalDefinition.ContainingType: { IsExtension: true, ExtensionParameter: { } parameter } }:
                return DisposedByReturnValue(Target.Create(target.Source, parameter, target.Declaration), recursion);
            case IFieldSymbol _:
            case IPropertySymbol _:
                return false;
        }

        if (target is { Symbol: IParameterSymbol primaryConstructorParameter, Declaration: TypeDeclarationSyntax } &&
            IsCapturedAndDisposed(primaryConstructorParameter, recursion))
        {
            return true;
        }

        if (target.Declaration is { })
        {
            using var walker = UsagesWalker.Borrow(target.Symbol, target.Declaration, recursion.SemanticModel, recursion.CancellationToken);
            foreach (var usage in walker.Usages)
            {
                if (Assigns(usage, recursion, out var fieldOrProperty) &&
                    DisposableMember.IsDisposed(fieldOrProperty, target.Symbol.ContainingType, recursion.SemanticModel, recursion.CancellationToken))
                {
                    return true;
                }

                if (usage.Parent is ArgumentSyntax argument &&
                    recursion.Target(argument) is { } argumentTarget &&
                    DisposedByReturnValue(argumentTarget, recursion, out var invocationOrObjectCreation) &&
                    Returns(invocationOrObjectCreation, recursion))
                {
                    return true;
                }
            }
        }

        return false;

        // A parameter of a primary constructor that the Dispose method disposes, directly or through a positional record property, is owned by the created instance.
        static bool IsCapturedAndDisposed(IParameterSymbol parameter, Recursion recursion)
        {
            if (InitializesPositionalProperty(parameter, recursion.CancellationToken, out var positionalProperty) &&
                DisposableMember.IsDisposed(positionalProperty, parameter.ContainingType, recursion.SemanticModel, recursion.CancellationToken))
            {
                return true;
            }

            using var walker = DisposeWalker.Borrow(parameter.ContainingType, recursion.SemanticModel, recursion.CancellationToken);
            return walker.IsMemberDisposed(parameter);
        }

        bool? LeavesOpen(IMethodSymbol method)
        {
            if (TryFindLeaveOpenParameter(method, out var leaveOpenParameter))
            {
                if (target.Source is InvocationExpressionSyntax { Parent: MemberAccessExpressionSyntax { Parent: InvocationExpressionSyntax parent } } &&
                    parent.TryFindArgument(leaveOpenParameter, out var leaveOpenArgument))
                {
                    return leaveOpenArgument.Expression is LiteralExpressionSyntax { Token.ValueText: "true" };
                }

                return leaveOpenParameter.HasExplicitDefaultValue &&
                       leaveOpenParameter.ExplicitDefaultValue is true;
            }

            return method switch
            {
                { IsExtensionMethod: true, ContainingType.ContainingNamespace: { MetadataName: "Reactive", ContainingNamespace.MetadataName: "Gu" } } => false,
                { IsExtensionMethod: true, ContainingType.ContainingNamespace: { MetadataName: "Reactive", ContainingNamespace: { MetadataName: "Wpf", ContainingNamespace.MetadataName: "Gu" } } } => false,
                _ => null,
            };
        }
    }
}
