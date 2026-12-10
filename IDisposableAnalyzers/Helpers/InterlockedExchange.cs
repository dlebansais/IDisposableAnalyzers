namespace IDisposableAnalyzers;

using System.Diagnostics.CodeAnalysis;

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
}
