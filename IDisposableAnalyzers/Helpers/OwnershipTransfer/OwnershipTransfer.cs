namespace IDisposableAnalyzers;

using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

/// <summary>
/// The parameters that the IDisposableAnalyzers.json file of the project declares as taking ownership of the instance passed to them.
/// </summary>
internal static class OwnershipTransfer
{
    // The helpers only get a semantic model: the configuration is found through its compilation.
    private static readonly ConditionalWeakTable<Compilation, OwnershipTransferConfiguration> Configurations = new();

    /// <summary>
    /// Reads the configuration of the compilation, before the analyzer registers its actions.
    /// Every analyzer that uses <see cref="IsTransferred"/> calls this in its compilation start action: analyzers run concurrently, and the actions of an analyzer run after its compilation start action.
    /// </summary>
    internal static void Register(Compilation compilation, AnalyzerOptions options, CancellationToken cancellationToken)
    {
        _ = Configurations.GetValue(compilation, _ => OwnershipTransferConfiguration.Find(options.AdditionalFiles, cancellationToken));
    }

    /// <summary>
    /// Gets whether an entry of the configuration matches the parameter, also when only its assembly differs.
    /// </summary>
    internal static bool IsTransferred(IParameterSymbol parameter, Compilation compilation)
    {
        if (!Configurations.TryGetValue(compilation, out var configuration) ||
            configuration.Options.Count == 0)
        {
            return false;
        }

        foreach (var (ordinal, member) in Forms(parameter))
        {
            foreach (var option in configuration.Options)
            {
                if (option.Match(ordinal, member) != OwnershipTransferOption.MatchKind.None)
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>
    /// Gets the forms of a constructor, method or indexer that an entry can name, with the index of the parameter in each:
    /// an extension method called on its receiver and as declared, and a member of a generic type or a generic method as used and as declared.
    /// </summary>
    internal static IEnumerable<(int Ordinal, ISymbol Member)> Forms(IParameterSymbol parameter)
    {
        foreach (var candidate in Distinct(parameter, parameter.OriginalDefinition))
        {
            yield return (candidate.Ordinal, candidate.ContainingSymbol);
            if (candidate.ContainingSymbol is IMethodSymbol method)
            {
                if (method.ReducedFrom is { } declared)
                {
                    yield return (candidate.Ordinal + 1, declared);
                }
                else if (method.IsExtensionMethod &&
                         candidate.Ordinal > 0 &&
                         method.ReduceExtensionMethod(method.Parameters[0].Type) is { } reduced)
                {
                    yield return (candidate.Ordinal - 1, reduced);
                }
            }
        }

        static IEnumerable<IParameterSymbol> Distinct(IParameterSymbol first, IParameterSymbol second)
        {
            yield return first;
            if (!SymbolEqualityComparer.Default.Equals(first, second))
            {
                yield return second;
            }
        }
    }
}
