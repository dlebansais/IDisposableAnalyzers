namespace IDisposableAnalyzers;

using System.Diagnostics.CodeAnalysis;
using System.Threading;

using Gu.Roslyn.AnalyzerExtensions;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

internal static class InterlockedExchange
{
    // The arguments of Interlocked.Exchange(ref location1, value) and Interlocked.CompareExchange(ref location1, value, comparand).
    // They are matched by parameter, so that named arguments in any order are found.
    internal static bool TryGetArguments(IMethodSymbol method, InvocationExpressionSyntax invocation, [NotNullWhen(true)] out ArgumentSyntax? location, [NotNullWhen(true)] out ArgumentSyntax? value)
    {
        location = null;
        value = null;
        return method is { MetadataName: "Exchange" or "CompareExchange", Parameters.Length: > 1 } &&
               method.ContainingType == KnownSymbols.Interlocked &&
               method.Parameters[0].RefKind == RefKind.Ref &&
               invocation.TryFindArgument(method.Parameters[0], out location) &&
               invocation.TryFindArgument(method.Parameters[1], out value);
    }

    // The statement Interlocked.Exchange(ref x, value); or _ = Interlocked.Exchange(ref x, value); loses the previous value of x.
    internal static bool IsResultDiscarded(InvocationExpressionSyntax invocation, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        return invocation.Parent switch
        {
            ExpressionStatementSyntax => true,
            AssignmentExpressionSyntax { Left: IdentifierNameSyntax { Identifier.ValueText: "_" } left, Parent: ExpressionStatementSyntax }
                => semanticModel.GetSymbolInfo(left, cancellationToken).Symbol is IDiscardSymbol,
            _ => false,
        };
    }
}
