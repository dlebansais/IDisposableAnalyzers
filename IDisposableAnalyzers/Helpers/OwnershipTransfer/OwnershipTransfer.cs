namespace IDisposableAnalyzers;

using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;

using Gu.Roslyn.AnalyzerExtensions;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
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
    /// A property of a record that a positional parameter initializes acquires ownership like the parameter.
    /// A declaration on a member of an interface or on a virtual member is a contract, which also applies to the members that implement or override it.
    /// </summary>
    internal static bool IsTransferred(IParameterSymbol parameter, Compilation compilation)
    {
        // An out or ref parameter does not acquire ownership: the value of an out parameter goes to the caller, a ref parameter passes it both ways.
        if (parameter.RefKind is RefKind.Out or RefKind.Ref)
        {
            return false;
        }

        return IsDeclared(parameter, compilation) ||
               Contract.Parameters(parameter).Any(x => IsDeclared(x, compilation)) ||
               (PropertyOfValue(parameter) is { } property &&
                (Contract.Members(property).Any(x => HasAttribute(x)) ||
                 (PositionalParameter(property) is { } positional && IsTransferred(positional, compilation))));
    }

    /// <summary>
    /// Gets whether the parameter acquires ownership of the instance passed to it.
    /// The parameter of an extension block is shared by its members: the one that contains the location tells which entries of the configuration apply.
    /// </summary>
    internal static bool IsTransferred(IParameterSymbol parameter, SyntaxNode? location, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        return parameter.ContainingSymbol is INamedTypeSymbol { IsExtension: true } &&
               location is not null &&
               ExtensionBlockMethod(location, semanticModel, cancellationToken) is { } method &&
               Receiver(method) is { } receiver
                   ? IsTransferred(receiver, semanticModel.Compilation)
                   : IsTransferred(parameter, semanticModel.Compilation);
    }

    /// <summary>
    /// Gets whether the instance acquires ownership of the values assigned to the property: the value of its setter is a parameter that acquires ownership.
    /// </summary>
    internal static bool IsAcquiring(IPropertySymbol property, Compilation compilation)
    {
        return property.SetMethod is { Parameters: { Length: > 0 } parameters } &&
               IsTransferred(parameters[parameters.Length - 1], compilation);
    }

    /// <summary>
    /// Gets whether the compiler stores the values assigned to the property, of which the instance acquires ownership, in the backing field of an auto-property or of the field keyword.
    /// No field shows that the instance holds a value it has to dispose, as with a declared backing field: the property itself does.
    /// </summary>
    internal static bool IsAcquiringStorage(IPropertySymbol property, Compilation compilation)
    {
        return property is { IsStatic: false, IsAbstract: false } &&
               property.IsAutoProperty() &&
               IsAcquiring(property, compilation);
    }

    /// <summary>
    /// Gets the parameter that receives the instance on which an extension method is called, null for a method that is not an extension.
    /// The receiver of a method of an extension block is the first parameter of the static method that implements it, with the attributes of the parameter of the block.
    /// </summary>
    internal static IParameterSymbol? Receiver(IMethodSymbol method)
    {
        return method switch
        {
            { ReducedFrom.Parameters: { Length: > 0 } parameters } => parameters[0],
            { IsStatic: false, OriginalDefinition.AssociatedExtensionImplementation.Parameters: { Length: > 0 } parameters } => parameters[0],
            _ => null,
        };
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
    /// and the indexer of a parameter of its accessors. A member of an extension block has the forms of the static method that implements it.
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
                else if (method.AssociatedExtensionImplementation is { } implementation)
                {
                    var ordinal = method.IsStatic ? candidate.Ordinal : candidate.Ordinal + 1;
                    yield return (ordinal, implementation);
                    if (Reduced(implementation, ordinal) is { } reducedImplementation)
                    {
                        yield return (ordinal - 1, reducedImplementation);
                    }
                }
                else if (Reduced(method, candidate.Ordinal) is { } reduced)
                {
                    yield return (candidate.Ordinal - 1, reduced);
                }
            }
        }

        // The form of an extension method called on its receiver, which has no parameter for the receiver.
        static IMethodSymbol? Reduced(IMethodSymbol method, int ordinal)
        {
            return method.IsExtensionMethod && ordinal > 0
                ? method.ReduceExtensionMethod(method.Parameters[0].Type)
                : null;
        }
    }

    // The method or accessor of an extension block that is or contains the location.
    private static IMethodSymbol? ExtensionBlockMethod(SyntaxNode location, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        return location.FirstAncestorOrSelf<SyntaxNode>(x => x is BaseMethodDeclarationSyntax or AccessorDeclarationSyntax) is { } declaration
            ? semanticModel.SemanticModelFor(declaration)?.GetDeclaredSymbol(declaration, cancellationToken) as IMethodSymbol
            : null;
    }

    // Whether the parameter itself has the attribute or an entry, without those of the members that its member implements or overrides.
    private static bool IsDeclared(IParameterSymbol parameter, Compilation compilation)
    {
        if (HasAttribute(parameter) ||
            (PropertyOfValue(parameter) is { } property && HasAttribute(property)))
        {
            return true;
        }

        // A reduced extension method has no parameter for the receiver: the declared parameter after it has the attributes.
        return (parameter.ContainingSymbol is IMethodSymbol { ReducedFrom: { } declared } &&
                parameter.Ordinal + 1 < declared.Parameters.Length &&
                HasAttribute(declared.Parameters[parameter.Ordinal + 1])) ||
               IsConfigured(parameter, compilation);
    }

    private static bool HasAttribute(ISymbol symbol)
    {
        return symbol.GetAttributes().Any(x => IsAcquireOwnership(x)) ||
               symbol.OriginalDefinition.GetAttributes().Any(x => IsAcquireOwnership(x));
    }

    // The property of which the parameter is the value in the setter, the last parameter after those of an indexer, null for another parameter.
    private static IPropertySymbol? PropertyOfValue(IParameterSymbol parameter)
    {
        return parameter.ContainingSymbol is IMethodSymbol { MethodKind: MethodKind.PropertySet, AssociatedSymbol: IPropertySymbol property } setter &&
               parameter.Ordinal == setter.Parameters.Length - 1
                   ? property
                   : null;
    }

    // The parameter of the primary constructor of a record that initializes the property: the compiler declares the property for it, or the property is declared as `public A A { get; init; } = A;`.
    private static IParameterSymbol? PositionalParameter(IPropertySymbol property)
    {
        if (property is not { IsStatic: false, ContainingType.IsRecord: true, OriginalDefinition.DeclaringSyntaxReferences: { Length: 1 } references })
        {
            return null;
        }

        var declaration = references[0].GetSyntax();
        foreach (var constructor in property.OriginalDefinition.ContainingType.InstanceConstructors)
        {
            foreach (var parameter in constructor.Parameters)
            {
                if (parameter.Name == property.Name &&
                    parameter.DeclaringSyntaxReferences.Length == 1 &&
                    parameter.DeclaringSyntaxReferences[0].GetSyntax() is ParameterSyntax { Parent.Parent: TypeDeclarationSyntax } positional &&
                    (positional == declaration || IsInitializedWithParameter()))
                {
                    return parameter;
                }
            }
        }

        return null;

        // In the initializer, the name is the parameter and not the property.
        bool IsInitializedWithParameter()
        {
            return declaration is PropertyDeclarationSyntax { Initializer.Value: { } value } &&
                   (value is BinaryExpressionSyntax { RawKind: (int)SyntaxKind.CoalesceExpression, Left: { } left } ? left : value) is IdentifierNameSyntax name &&
                   name.Identifier.ValueText == property.Name;
        }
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
