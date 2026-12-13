namespace IDisposableAnalyzers;

using System.Linq;
using System.Threading;

using Gu.Roslyn.AnalyzerExtensions;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

internal static partial class Disposable
{
    // True when a local gets the value of the parameter before the location that assigns the parameter, and the method returns the local without doing anything else with the value.
    internal static bool IsPreviousValueOnlyReturned(IParameterSymbol parameter, ExpressionSyntax location, RefArgumentEffects refArgumentEffects, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        if (location.FirstAncestor<BlockSyntax>() is null ||
            IsDisposedBefore(parameter, location, semanticModel, cancellationToken, refArgumentEffects))
        {
            return false;
        }

        using var walker = UsagesWalker.Borrow(new LocalOrParameter(parameter), semanticModel, cancellationToken);
        return walker.Usages.Any(x => x.SpanStart < location.SpanStart &&
                                      !location.Contains(x) &&
                                      x.IsExecutedBefore(location) != ExecutedBefore.No &&
                                      HolderOf(x, semanticModel, cancellationToken) is { } holder &&
                                      IsOnlyReturned(holder, parameter.ContainingType, semanticModel, cancellationToken));
    }

    // True when the method returns the value, directly or in a local, without doing anything else with it.
    internal static bool IsOnlyReturned(ExpressionSyntax value, INamedTypeSymbol containingType, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        if (HolderOf(value, semanticModel, cancellationToken) is { } holder)
        {
            return IsOnlyReturned(holder, containingType, semanticModel, cancellationToken);
        }

        using var recursion = Recursion.Borrow(containingType, semanticModel, cancellationToken);
        return Returns(value, recursion);
    }

    // The statement M(); or _ = M();, or the body of a method such as void N() => M();
    internal static bool IsResultDiscarded(InvocationExpressionSyntax invocation, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        return InterlockedExchange.IsResultDiscarded(invocation, semanticModel, cancellationToken) ||
               (invocation.Parent is ArrowExpressionClauseSyntax arrow && DiscardsValue(arrow));
    }

    private static bool IsOnlyReturned(ILocalSymbol holder, INamedTypeSymbol containingType, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        if (IsDeclaredWithUsing(holder, cancellationToken))
        {
            return false;
        }

        using var recursion = Recursion.Borrow(containingType, semanticModel, cancellationToken);
        using var walker = UsagesWalker.Borrow(new LocalOrParameter(holder), semanticModel, cancellationToken);
        return walker.Usages.Any(x => Returns(x, Restart(recursion))) &&
               !walker.Usages.Any(x => IsHandled(x));

        bool IsHandled(ExpressionSyntax usage)
        {
            return Disposes(usage, Restart(recursion)) ||
                   DisposedByReturnValue(usage, Restart(recursion), out _) ||
                   (!Returns(usage, Restart(recursion)) && IsHandedOff(usage, recursion));
        }
    }

    private static ILocalSymbol? HolderOf(ExpressionSyntax value, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        return value.Parent switch
        {
            EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax declarator }
                => semanticModel.GetDeclaredSymbol(declarator, cancellationToken) as ILocalSymbol,
            AssignmentExpressionSyntax { RawKind: (int)SyntaxKind.SimpleAssignmentExpression, Left: { } left, Right: { } right }
                when right == value
                => semanticModel.GetSymbolSafe(left, cancellationToken) as ILocalSymbol,
            _ => null,
        };
    }
}
