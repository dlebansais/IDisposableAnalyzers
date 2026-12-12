namespace IDisposableAnalyzers;

using System.Threading;

using Gu.Roslyn.AnalyzerExtensions;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

internal static class DisposableMember
{
    internal static bool IsDisposed(FieldOrPropertyAndDeclaration member, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        return IsDisposed(member.FieldOrProperty, member.FieldOrProperty.ContainingType, semanticModel, cancellationToken);
    }

    internal static bool IsDisposed(FieldOrProperty member, INamedTypeSymbol context, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        using var walker = DisposeWalker.Borrow(context, semanticModel, cancellationToken);
        if (walker.IsMemberDisposed(member.Symbol))
        {
            return true;
        }

        if (context.IsAssignableTo(KnownSymbols.SystemWindowsFormsForm, semanticModel.Compilation) &&
            Winform.IsAddedToComponents(member, context, semanticModel, cancellationToken))
        {
            return true;
        }

        return false;
    }

    internal static bool IsDisposed(FieldOrProperty member, IMethodSymbol disposeMethod, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        if (disposeMethod.TrySingleMethodDeclaration(cancellationToken, out var disposeMethodDeclaration))
        {
            return IsDisposed(member, disposeMethodDeclaration, semanticModel, cancellationToken);
        }

        return false;
    }

    internal static bool IsDisposed(FieldOrProperty member, MethodDeclarationSyntax disposeMethod, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        return IsDisposed(member, disposeMethod, isNullAssignmentIgnored: false, semanticModel, cancellationToken);
    }

    // A method that uses the member is assumed to dispose it. Setting it to null can be ignored, because it does not dispose anything.
    internal static bool IsDisposed(FieldOrProperty member, MethodDeclarationSyntax disposeMethod, bool isNullAssignmentIgnored, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        using var walker = DisposeWalker.Borrow(disposeMethod, semanticModel, cancellationToken);
        if (Disposable.IsAssignableFrom(member.Type, semanticModel.Compilation))
        {
            foreach (var dispose in walker.Invocations)
            {
                if (dispose.IsDisposing(member.Symbol, semanticModel, cancellationToken))
                {
                    return true;
                }
            }
        }

        foreach (var candidate in walker.Identifiers)
        {
            if (candidate.Identifier.Text == member.Name &&
                semanticModel.TryGetSymbol(candidate, cancellationToken, out var candidateSymbol) &&
               SymbolComparer.Equal(candidateSymbol.OriginalDefinition, member.Symbol) &&
               !(isNullAssignmentIgnored && IsSetToNull(candidate)))
            {
                return true;
            }
        }

        return false;

        static bool IsSetToNull(IdentifierNameSyntax candidate)
        {
            ExpressionSyntax assigned = candidate.Parent is MemberAccessExpressionSyntax memberAccess && memberAccess.Name == candidate
                ? memberAccess
                : candidate;
            return assigned.Parent is AssignmentExpressionSyntax assignment &&
                   assignment.Left == assigned &&
                   NullValue.Is(assignment.Right);
        }
    }
}
