namespace IDisposableAnalyzers;

using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

/// <summary>
/// The parameters that acquire ownership of the instance passed to them, declared with the AcquireOwnership attribute or in the IDisposableAnalyzers.json file of the project.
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
    /// Gets whether the parameter acquires ownership of the instance passed to it: it has the AcquireOwnership attribute, it is the value of a property setter with the attribute,
    /// or an entry of the configuration matches it, also when only its assembly differs. An out or ref parameter never does.
    /// </summary>
    internal static bool IsTransferred(IParameterSymbol parameter, Compilation compilation)
    {
        // An out or ref parameter does not acquire ownership: the value of an out parameter goes to the caller, a ref parameter passes it both ways.
        if (parameter.RefKind is RefKind.Out or RefKind.Ref)
        {
            return false;
        }

        return HasAttribute(parameter) ||
               IsConfigured(parameter, compilation);
    }

    /// <summary>
    /// Gets whether the attribute is the AcquireOwnership attribute.
    /// It is matched by name: each project that uses it has its own internal copy, added by the package, and the 4.x versions had a public one in the IDisposableAnalyzers.Attributes assembly.
    /// </summary>
    internal static bool IsAcquireOwnership(AttributeData attribute)
    {
        return attribute.AttributeClass is { Name: "AcquireOwnershipAttribute", ContainingNamespace: { Name: "IDisposableAnalyzers", ContainingNamespace.IsGlobalNamespace: true } };
    }

    /// <summary>
    /// Gets the forms of a constructor, method or indexer that an entry can name, with the index of the parameter in each:
    /// an extension method called on its receiver and as declared, a member of a generic type or a generic method as used and as declared,
    /// and the indexer of a parameter of its accessors.
    /// </summary>
    internal static IEnumerable<(int Ordinal, ISymbol Member)> Forms(IParameterSymbol parameter)
    {
        foreach (var candidate in Distinct(parameter, parameter.OriginalDefinition))
        {
            yield return (candidate.Ordinal, candidate.ContainingSymbol);
            if (candidate.ContainingSymbol is IMethodSymbol method)
            {
                if (IndexerOf(candidate) is { } indexer)
                {
                    yield return (candidate.Ordinal, indexer);
                }
                else if (method.ReducedFrom is { } declared)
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
    }

    private static bool HasAttribute(IParameterSymbol parameter)
    {
        foreach (var candidate in Distinct(parameter, parameter.OriginalDefinition))
        {
            if (candidate.GetAttributes().Any(x => IsAcquireOwnership(x)))
            {
                return true;
            }

            switch (candidate.ContainingSymbol)
            {
                // A reduced extension method has no parameter for the receiver: the declared parameter after it has the attributes.
                case IMethodSymbol { ReducedFrom: { } declared }
                    when candidate.Ordinal + 1 < declared.Parameters.Length &&
                         declared.Parameters[candidate.Ordinal + 1].GetAttributes().Any(x => IsAcquireOwnership(x)):
                    return true;

                // The value of a setter, the last parameter after those of an indexer.
                case IMethodSymbol { MethodKind: MethodKind.PropertySet, AssociatedSymbol: IPropertySymbol property } setter
                    when candidate.Ordinal == setter.Parameters.Length - 1 &&
                         (property.GetAttributes().Any(x => IsAcquireOwnership(x)) ||
                          property.OriginalDefinition.GetAttributes().Any(x => IsAcquireOwnership(x))):
                    return true;
            }
        }

        return false;
    }

    private static bool IsConfigured(IParameterSymbol parameter, Compilation compilation)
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

    // The indexer whose parameter the parameter of an accessor repeats, null for the value of a setter and outside of an indexer.
    private static IPropertySymbol? IndexerOf(IParameterSymbol parameter)
    {
        return parameter.ContainingSymbol is IMethodSymbol { MethodKind: MethodKind.PropertyGet or MethodKind.PropertySet, AssociatedSymbol: IPropertySymbol { IsIndexer: true } indexer } &&
               parameter.Ordinal < indexer.Parameters.Length
                   ? indexer
                   : null;
    }

    private static IEnumerable<IParameterSymbol> Distinct(IParameterSymbol first, IParameterSymbol second)
    {
        yield return first;
        if (!SymbolEqualityComparer.Default.Equals(first, second))
        {
            yield return second;
        }
    }
}
