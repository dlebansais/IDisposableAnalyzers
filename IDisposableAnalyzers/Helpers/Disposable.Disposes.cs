namespace IDisposableAnalyzers;

using System.Threading;

using Gu.Roslyn.AnalyzerExtensions;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

internal static partial class Disposable
{
    internal static bool DisposesAfter(ILocalSymbol local, ExpressionSyntax location, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        if (local.TrySingleDeclaration(cancellationToken, out var declaration) &&
            declaration is { Parent: VariableDeclarationSyntax { Parent: UsingStatementSyntax _ } }
                        or { Parent: VariableDeclarationSyntax { Parent: LocalDeclarationStatementSyntax { UsingKeyword.ValueText: "using" } } })
        {
            return true;
        }

        using var recursion = Recursion.Borrow(local.ContainingType, semanticModel, cancellationToken);
        using var walker = UsagesWalker.Borrow(new LocalOrParameter(local), recursion.SemanticModel, recursion.CancellationToken);
        foreach (var usage in walker.Usages)
        {
            if (location.IsExecutedBefore(usage).IsEither(ExecutedBefore.Yes, ExecutedBefore.Maybe) &&
                Disposes(usage, recursion))
            {
                return true;
            }
        }

        return false;
    }

    internal static bool Disposes(ILocalSymbol local, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        if (local.TrySingleDeclaration(cancellationToken, out var declaration))
        {
            switch (declaration)
            {
                case { Parent: VariableDeclarationSyntax { Parent: UsingStatementSyntax _ } }:
                case { Parent: VariableDeclarationSyntax { Parent: LocalDeclarationStatementSyntax { UsingKeyword.ValueText: "using" } } }:
                    return true;
            }
        }

        using var recursion = Recursion.Borrow(local.ContainingType, semanticModel, cancellationToken);
        using var walker = UsagesWalker.Borrow(new LocalOrParameter(local), recursion.SemanticModel, recursion.CancellationToken);
        foreach (var usage in walker.Usages)
        {
            if (Disposes(usage, recursion))
            {
                return true;
            }
        }

        return false;
    }

    private static bool Disposes<TSource, TSymbol, TNode>(Target<TSource, TSymbol, TNode> target, Recursion recursion)
        where TSource : SyntaxNode
        where TSymbol : class, ISymbol
        where TNode : SyntaxNode
    {
        // A parameter of a primary constructor disposed in a member is owned by the instance, see DisposedByReturnValue.
        if (target.Declaration is { } and not TypeDeclarationSyntax)
        {
            using var walker = UsagesWalker.Borrow(target.Symbol, target.Declaration, recursion.SemanticModel, recursion.CancellationToken);
            foreach (var usage in walker.Usages)
            {
                if (Disposes(usage, recursion))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static bool Disposes(ExpressionSyntax candidate, Recursion recursion)
    {
        return candidate switch
        {
            { Parent: UsingStatementSyntax _ }
                => true,
            { Parent: EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax { Parent: VariableDeclarationSyntax { Parent: UsingStatementSyntax } } } }
                => true,
            { Parent: EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax { Parent: VariableDeclarationSyntax { Parent: LocalDeclarationStatementSyntax { UsingKeyword.ValueText: "using" } } } } }
                => true,
            { }
                when Identity(candidate, recursion) is { } id &&
                     Disposes(id, recursion)
                => true,
            { Parent: IsPatternExpressionSyntax { Pattern: DeclarationPatternSyntax { Designation: SingleVariableDesignationSyntax designation } } }
                => DisposesPatternVariable(designation),
            { Parent: IsPatternExpressionSyntax { Pattern: RecursivePatternSyntax { Designation: SingleVariableDesignationSyntax designation } } }
                => DisposesPatternVariable(designation),
            { Parent: ForEachStatementSyntax parent }
                when parent.Expression == candidate
                => true,
            { Parent: ConditionalAccessExpressionSyntax { WhenNotNull: InvocationExpressionSyntax invocation } }
                => IsDisposeOrReturnValueDisposed(invocation),
            { Parent: MemberAccessExpressionSyntax { Parent: InvocationExpressionSyntax invocation } }
                when invocation.IsSymbol(KnownSymbols.SystemWindowsFormsControl.Show,             recursion.SemanticModel, recursion.CancellationToken) ||
                     invocation.IsSymbol(KnownSymbols.WebApplication.Run,                         recursion.SemanticModel, recursion.CancellationToken) ||
                     invocation.IsSymbol(KnownSymbols.WebApplication.RunAsync,                    recursion.SemanticModel, recursion.CancellationToken) ||
                     invocation.IsSymbol(KnownSymbols.HostingAbstractionsHostExtensions.Run,      recursion.SemanticModel, recursion.CancellationToken) ||
                     invocation.IsSymbol(KnownSymbols.HostingAbstractionsHostExtensions.RunAsync, recursion.SemanticModel, recursion.CancellationToken)
                => true,
            { Parent: MemberAccessExpressionSyntax { Parent: InvocationExpressionSyntax invocation } }
                => IsDisposeOrReturnValueDisposed(invocation),
            { Parent: ConditionalAccessExpressionSyntax parent }
                => DisposedByReturnValue(parent, recursion, out var creation) &&
               Disposes(creation, recursion),
            { Parent: MemberAccessExpressionSyntax parent }
                => DisposedByReturnValue(parent, recursion, out var creation) &&
               Disposes(creation, recursion),
            { Parent: AssignmentExpressionSyntax { Left: { } left } assignment }
                when left == candidate
                => Disposes(assignment, recursion),
            { Parent: EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax variableDeclarator } }
                when recursion.Target(variableDeclarator) is { } target
                => Disposes(target, recursion),
            { Parent: ArgumentSyntax { Parent: ArgumentListSyntax { Parent: InvocationExpressionSyntax invocation } } }
                when Winform.IsComponentsAdd(invocation, recursion.SemanticModel, recursion.CancellationToken)
                => true,
            { Parent: ArgumentSyntax argument }
                when recursion.Target(argument) is { } target
                => (DisposedByReturnValue(target, recursion, out var wrapper) &&
                    Disposes(wrapper, recursion)) ||
                   Disposes(target, recursion),
            _ => false,
        };

        bool DisposesPatternVariable(SingleVariableDesignationSyntax designation)
        {
            if (recursion.SemanticModel.TryGetSymbol(designation, recursion.CancellationToken, out var local))
            {
                using var walker = UsagesWalker.Borrow(new LocalOrParameter(local), recursion.SemanticModel, recursion.CancellationToken);
                foreach (var usage in walker.Usages)
                {
                    if (Disposes(usage, recursion))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        bool IsDisposeOrReturnValueDisposed(InvocationExpressionSyntax invocation)
        {
            if (DisposeCall.MatchAny(invocation, recursion.SemanticModel, recursion.CancellationToken) is { })
            {
                return true;
            }

            return DisposedByReturnValue(invocation, recursion, out var creation) &&
                   Disposes(creation, recursion);
        }
    }
}
