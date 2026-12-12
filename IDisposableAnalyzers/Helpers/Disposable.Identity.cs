namespace IDisposableAnalyzers;

using System.Threading;

using Gu.Roslyn.AnalyzerExtensions;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

internal static partial class Disposable
{
    internal static bool AssumeIsIdentity(IMethodSymbol method)
    {
        return method switch
        {
            { DeclaringSyntaxReferences.Length: 0, IsExtensionMethod: true }
                when method.TryGetThisParameter(out var parameter) &&
                     parameter.ContainingSymbol is IMethodSymbol extensionMethod
                => TypeSymbolComparer.Equal(extensionMethod.ReturnType, parameter.Type),
            { DeclaringSyntaxReferences.Length: 0, IsStatic: false, ContainingType.IsExtension: true }
                when method.TryGetThisParameter(out var parameter)
                => TypeSymbolComparer.Equal(method.OriginalDefinition.ReturnType, parameter.Type),
            { DeclaringSyntaxReferences.Length: 0, IsStatic: false }
                => !method.MetadataName.Contains("Open") &&
                   !method.MetadataName.Contains("Create") &&
                   TypeSymbolComparer.Equal(method.ReturnType, method.ContainingType),
            _ => false,
        };
    }

    // A method declared in source that returns its receiver, such as a fluent extension method.
    internal static bool ReturnsReceiver(InvocationExpressionSyntax invocation, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        if (Recursion.Borrow(invocation, semanticModel, cancellationToken) is { } recursion)
        {
            using (recursion)
            {
                return recursion.Method(invocation) is { Declaration: { } } target &&
                       IsIdentity(target, recursion);
            }
        }

        return false;
    }

    // The outermost expression that has the value of candidate. Generated code can chain thousands of calls, so the chain is followed in a loop: a recursion overflows the stack.
    private static ExpressionSyntax? Identity(ExpressionSyntax candidate, Recursion recursion)
    {
        var identity = IdentityParent(candidate, recursion);
        for (var parent = identity; parent is { }; parent = IdentityParent(parent, recursion))
        {
            identity = parent;
        }

        return identity;
    }

    private static ExpressionSyntax? IdentityParent(ExpressionSyntax candidate, Recursion recursion)
    {
        return candidate switch
        {
            { Parent: ArgumentSyntax { Parent: ArgumentListSyntax { Parent: InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name: SimpleNameSyntax { Identifier.ValueText: "FromResult" } } } invocation } } }
                when invocation.IsSymbol(KnownSymbols.Task.FromResult, recursion.SemanticModel, recursion.CancellationToken) ||
                     invocation.IsSymbol(KnownSymbols.ValueTask.FromResult, recursion.SemanticModel, recursion.CancellationToken)
                => invocation,
            { Parent: ArgumentSyntax { Parent: ArgumentListSyntax { Parent: ObjectCreationExpressionSyntax { } objectCreation } } }
                when objectCreation.IsType(KnownSymbols.ValueTaskOfT, recursion.SemanticModel, recursion.CancellationToken)
                => objectCreation,
            { Parent: ArgumentSyntax { Parent.Parent: ImplicitObjectCreationExpressionSyntax objectCreation } }
                when recursion.SemanticModel.GetType(objectCreation, recursion.CancellationToken) == KnownSymbols.ValueTaskOfT
                => objectCreation,
            { Parent: ArgumentSyntax { Parent: ArgumentListSyntax { Parent: InvocationExpressionSyntax invocation } } argument }
                when recursion.Target(argument) is { } target &&
                     IsIdentity(target, recursion)
                => invocation,
            { Parent: AwaitExpressionSyntax parent }
                => parent,
            { Parent: BinaryExpressionSyntax { OperatorToken.ValueText: "as" } parent }
                => parent,
            { Parent: BinaryExpressionSyntax { OperatorToken.ValueText: "??" } parent }
                => parent,
            { Parent: CastExpressionSyntax parent }
                => parent,
            { Parent: ConditionalExpressionSyntax parent }
                => parent,
            { Parent: ConditionalAccessExpressionSyntax parent }
                when parent.WhenNotNull == candidate
                => parent,
            { Parent: LambdaExpressionSyntax { Parent: ArgumentSyntax { Parent: ArgumentListSyntax { Parent: InvocationExpressionSyntax invocation } } } }
                when invocation.IsSymbol(KnownSymbols.Task.Run, recursion.SemanticModel, recursion.CancellationToken)
                => invocation,
            { Parent: MemberAccessExpressionSyntax { Name: IdentifierNameSyntax { Identifier.ValueText: "ConfigureAwait" }, Parent: InvocationExpressionSyntax invocation } }
                => invocation,
            { Parent: MemberAccessExpressionSyntax { Parent: InvocationExpressionSyntax invocation } }
                when Await.AsTask(invocation, recursion.SemanticModel, recursion.CancellationToken) is { }
                => invocation,
            { Parent: MemberAccessExpressionSyntax { Name: IdentifierNameSyntax { Identifier.ValueText: "GetAwaiter" }, Parent: InvocationExpressionSyntax invocation } }
                => invocation,
            { Parent: MemberAccessExpressionSyntax { Expression: { } expression, Name: IdentifierNameSyntax { Identifier.ValueText: "GetResult" }, Parent: InvocationExpressionSyntax invocation } }
                when recursion.SemanticModel.TryGetNamedType(expression, recursion.CancellationToken, out var type) &&
                     type.IsAssignableTo(KnownSymbols.INotifyCompletion, recursion.SemanticModel.Compilation)
                => invocation,
            { Parent: MemberAccessExpressionSyntax { Expression: { } expression, Name: IdentifierNameSyntax { Identifier.ValueText: "Result" } } memberAccess }
                when recursion.SemanticModel.TryGetNamedType(expression, recursion.CancellationToken, out var type) &&
                     type.IsAssignableTo(KnownSymbols.Task, recursion.SemanticModel.Compilation)
                => memberAccess,
            { Parent: MemberAccessExpressionSyntax { Parent: InvocationExpressionSyntax invocation } }
                when recursion.Method(invocation) is { } target &&
                     IsIdentity(target, recursion)
                => invocation,
            { Parent: ReturnStatementSyntax returnStatement }
                when returnStatement.TryFirstAncestor(out LambdaExpressionSyntax? lambda) &&
                     lambda is { Parent: ArgumentSyntax { Parent: ArgumentListSyntax { Parent: InvocationExpressionSyntax invocation } } } &&
                     invocation.IsSymbol(KnownSymbols.Task.Run, recursion.SemanticModel, recursion.CancellationToken)
                => invocation,
            { Parent: SwitchExpressionArmSyntax { Parent: SwitchExpressionSyntax parent } arm }
                when arm.Expression == candidate
                => parent,
            { Parent: ParenthesizedExpressionSyntax parent }
                => parent,
            { Parent: PostfixUnaryExpressionSyntax { RawKind: (int)SyntaxKind.SuppressNullableWarningExpression } parent }
                => parent,
            _ => null,
        };
    }

    private static bool IsIdentity<TSource, TSymbol, TNode>(Target<TSource, TSymbol, TNode> target, Recursion recursion)
        where TSource : SyntaxNode
        where TSymbol : ISymbol
        where TNode : SyntaxNode
    {
        switch (target.Symbol)
        {
            case IMethodSymbol { DeclaringSyntaxReferences.Length: 0 } method
                 when AssumeIsIdentity(method):
                return true;
            case IParameterSymbol { Ordinal: 0, ContainingSymbol: IMethodSymbol { IsExtensionMethod: true, DeclaringSyntaxReferences.Length: 0 } method }
                when AssumeIsIdentity(method.OriginalDefinition):
                return true;
            case IMethodSymbol { MethodKind: MethodKind.ReducedExtension, ReducedFrom.Parameters: { } parameters }
                when target.Declaration is MethodDeclarationSyntax methodDeclaration &&
                     parameters.TryFirst(out var parameter):
                if (ReturnsParameter(methodDeclaration, parameter, recursion))
                {
                    return true;
                }

                break;
            case IMethodSymbol { IsStatic: false, ContainingType.IsExtension: true } method
                when target.Declaration is MethodDeclarationSyntax methodDeclaration &&
                     method.TryGetThisParameter(out var parameter):
                if (ReturnsParameter(methodDeclaration, parameter, recursion))
                {
                    return true;
                }

                break;

            case IMethodSymbol { IsStatic: false }
                when target.Declaration is MethodDeclarationSyntax methodDeclaration:
                using (var walker = Gu.Roslyn.AnalyzerExtensions.ReturnValueWalker.Borrow(methodDeclaration))
                {
                    foreach (var returnValue in walker.ReturnValues)
                    {
                        switch (returnValue)
                        {
                            case ThisExpressionSyntax:
                                return true;
                            case InvocationExpressionSyntax invocation:
                                return recursion.Target(invocation) switch
                                {
                                    { Symbol.IsStatic: false } next
                                        => next.Symbol.ContainingType.IsAssignableTo(target.Symbol.ContainingType, recursion.SemanticModel.Compilation) &&
                                           IsIdentity(next, recursion),
                                    { } => false,
                                    null => true,
                                };
                        }
                    }
                }

                break;
            case IFieldSymbol _:
            case IPropertySymbol _:
                return false;
        }

        if (target.Declaration is { })
        {
            using var walker = UsagesWalker.Borrow(target.Symbol, target.Declaration, recursion.SemanticModel, recursion.CancellationToken);
            foreach (var usage in walker.Usages)
            {
                switch (usage.Parent?.Kind())
                {
                    case SyntaxKind.ReturnStatement:
                    case SyntaxKind.ArrowExpressionClause:
                        return true;
                }

                if (Identity(usage, recursion) is { } id)
                {
                    switch (id.Parent?.Kind())
                    {
                        case SyntaxKind.ReturnStatement:
                        case SyntaxKind.ArrowExpressionClause:
                            return true;
                    }
                }
            }
        }

        return false;
    }

    private static bool ReturnsParameter(MethodDeclarationSyntax methodDeclaration, IParameterSymbol parameter, Recursion recursion)
    {
        using var walker = Gu.Roslyn.AnalyzerExtensions.ReturnValueWalker.Borrow(methodDeclaration);
        foreach (var returnValue in walker.ReturnValues)
        {
            if (returnValue is IdentifierNameSyntax identifierName &&
                identifierName.IsSymbol(parameter, recursion.SemanticModel, recursion.CancellationToken))
            {
                return true;
            }
        }

        return false;
    }
}
