namespace IDisposableAnalyzers;

using System.Collections.Generic;
using System.Linq;
using System.Threading;

using Gu.Roslyn.AnalyzerExtensions;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

internal static partial class InitializeAndCleanup
{
    // True when an initialize method, or a private method that only it calls, gives the member all its values, and the matching cleanup method disposes the member.
    // Setting the member to null, such as in the cleanup method, does not give it a value.
    internal static bool IsGivenValueInInitializeAndDisposed(FieldOrProperty fieldOrProperty, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        return IsGivenValueInInitializeAndDisposed(fieldOrProperty, semanticModel, cancellationToken, out _);
    }

    // True when, in addition, the assignment at the location runs once after each call of the initialize method, before any other value is given:
    // the previous value was disposed by the cleanup method.
    internal static bool IsFirstValueInInitializeAndDisposed(FieldOrProperty fieldOrProperty, ExpressionSyntax location, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        return location.FirstAncestor<MethodDeclarationSyntax>() is { } method &&
               !IsInLoopOrFunction(location) &&
               IsGivenValueInInitializeAndDisposed(fieldOrProperty, semanticModel, cancellationToken, out var values) &&
               values[0].FirstAncestor<MethodDeclarationSyntax>() == method &&
               !values.Any(x => x.SpanStart < location.SpanStart && Branch.CanRunAfter(location, x));
    }

    private static bool IsGivenValueInInitializeAndDisposed(FieldOrProperty fieldOrProperty, SemanticModel semanticModel, CancellationToken cancellationToken, out List<SyntaxNode> values)
    {
        values = new List<SyntaxNode>();
        if (fieldOrProperty.Initializer(cancellationToken) is { Value: { } initial } &&
            !NullValue.Is(initial))
        {
            return false;
        }

        values.AddRange(GivenValues(fieldOrProperty, semanticModel, cancellationToken));
        if (values.Count == 0 ||
            values[0].FirstAncestor<MethodDeclarationSyntax>() is not { } method ||
            values.Any(x => x.FirstAncestor<MethodDeclarationSyntax>() != method) ||
            FindInitialize(method, fieldOrProperty.ContainingType, semanticModel, cancellationToken) is not { } initialize)
        {
            return false;
        }

        return IsDisposedInFixtureDispose(fieldOrProperty, initialize, isNullAssignmentIgnored: true, semanticModel, cancellationToken) ||
               (FindCleanup(initialize, semanticModel, cancellationToken) is { } cleanup &&
                DisposableMember.IsDisposed(fieldOrProperty, cleanup, isNullAssignmentIgnored: true, semanticModel, cancellationToken));
    }

    // The assignments of the member, except those of null, and the ref and out arguments that can assign it.
    private static IEnumerable<SyntaxNode> GivenValues(FieldOrProperty fieldOrProperty, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        foreach (var typeDeclaration in TypeDeclarations(fieldOrProperty.ContainingType, cancellationToken))
        {
            foreach (var node in typeDeclaration.DescendantNodes())
            {
                switch (node)
                {
                    case AssignmentExpressionSyntax { Left: TupleExpressionSyntax tuple }
                        when tuple.DescendantNodes().OfType<ArgumentSyntax>().Any(x => IsMember(x.Expression)):
                        yield return node;
                        break;
                    case AssignmentExpressionSyntax { Left: { } left, Right: { } right }
                        when IsMember(left) &&
                             !NullValue.Is(right):
                        yield return node;
                        break;
                    case ArgumentSyntax argument
                        when !argument.RefKindKeyword.IsKind(SyntaxKind.None) &&
                             !argument.RefKindKeyword.IsKind(SyntaxKind.InKeyword) &&
                             IsMember(argument.Expression) &&
                             !IsExchangedWithNull(argument):
                        yield return node;
                        break;
                }
            }
        }

        bool IsMember(ExpressionSyntax expression)
        {
            var name = expression switch
            {
                IdentifierNameSyntax identifierName => identifierName,
                MemberAccessExpressionSyntax { Name: IdentifierNameSyntax memberName } => memberName,
                _ => null,
            };
            return name is { } &&
                   name.Identifier.ValueText == fieldOrProperty.Name &&
                   semanticModel.TryGetSymbol(expression, cancellationToken, out var symbol) &&
                   SymbolComparer.Equal(symbol.OriginalDefinition, fieldOrProperty.Symbol.OriginalDefinition);
        }

        bool IsExchangedWithNull(ArgumentSyntax argument)
        {
            return argument.Parent?.Parent is InvocationExpressionSyntax invocation &&
                   semanticModel.TryGetSymbol(invocation, cancellationToken, out var method) &&
                   InterlockedExchange.TryGetArguments(method, invocation, out var location, out var value) &&
                   location == argument &&
                   NullValue.Is(value.Expression);
        }
    }

    // The method itself when a framework calls it, or the initialize method that has the only call of a private method.
    private static MethodDeclarationSyntax? FindInitialize(MethodDeclarationSyntax method, INamedTypeSymbol containingType, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        if (IsCalledByFramework(method))
        {
            return method;
        }

        if (semanticModel.GetDeclaredSymbolSafe(method, cancellationToken) is not IMethodSymbol { DeclaredAccessibility: Accessibility.Private, ExplicitInterfaceImplementations.IsEmpty: true } symbol ||
            !SymbolComparer.Equal(symbol.ContainingType, containingType))
        {
            return null;
        }

        var references = TypeDeclarations(containingType, cancellationToken)
                         .SelectMany(x => x.DescendantNodes())
                         .OfType<SimpleNameSyntax>()
                         .Where(x => x.Identifier.ValueText == symbol.Name)
                         .Take(2)
                         .ToList();
        if (references.Count == 1 &&
            Invocation(references[0]) is { } invocation &&
            !IsInLoopOrFunction(invocation) &&
            invocation.FirstAncestor<MethodDeclarationSyntax>() is { } caller &&
            caller != method &&
            IsCalledByFramework(caller))
        {
            return caller;
        }

        return null;

        bool IsCalledByFramework(MethodDeclarationSyntax candidate)
        {
            return IsInitialize(candidate, semanticModel, cancellationToken) ||
                   IsInitializeAsync(candidate, semanticModel, cancellationToken);
        }

        static InvocationExpressionSyntax? Invocation(SimpleNameSyntax name)
        {
            return name.Parent switch
            {
                InvocationExpressionSyntax invocation => invocation,
                MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax, Parent: InvocationExpressionSyntax invocation } => invocation,
                _ => null,
            };
        }
    }

    private static bool IsInLoopOrFunction(SyntaxNode node)
    {
        foreach (var ancestor in node.Ancestors())
        {
            switch (ancestor)
            {
                case WhileStatementSyntax:
                case DoStatementSyntax:
                case ForStatementSyntax:
                case CommonForEachStatementSyntax:
                case AnonymousFunctionExpressionSyntax:
                case LocalFunctionStatementSyntax:
                    return true;
                case MemberDeclarationSyntax:
                    return false;
            }
        }

        return false;
    }
}
