namespace IDisposableAnalyzers;

using System.Diagnostics.CodeAnalysis;
using Gu.Roslyn.AnalyzerExtensions;
using Microsoft.CodeAnalysis;

internal static class MethodSymbolExt
{
    internal static bool TryGetThisParameter(this IMethodSymbol method, [NotNullWhen(true)] out IParameterSymbol? parameter)
    {
        if (method.IsExtensionMethod)
        {
            if (method.ReducedFrom is { } reduced)
            {
                return reduced.Parameters.TryFirst(out parameter);
            }

            return method.Parameters.TryFirst(out parameter);
        }

        // The receiver of a member of an extension block is the parameter of the block.
        if (method is { IsStatic: false, OriginalDefinition.ContainingType: { IsExtension: true, ExtensionParameter: { } extensionParameter } })
        {
            parameter = extensionParameter;
            return true;
        }

        parameter = null;
        return false;
    }
}
