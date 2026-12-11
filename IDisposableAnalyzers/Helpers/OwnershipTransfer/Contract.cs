namespace IDisposableAnalyzers;

using System.Collections.Generic;
using System.Collections.Immutable;

using Microsoft.CodeAnalysis;

/// <summary>
/// The members of interfaces and base types that a member implements or overrides. What they declare about ownership is a contract that also applies to the member.
/// </summary>
internal static class Contract
{
    /// <summary>
    /// Gets the parameters at the same position in the methods and indexers that the member of the parameter overrides or implements.
    /// </summary>
    internal static IEnumerable<IParameterSymbol> Parameters(IParameterSymbol parameter)
    {
        foreach (var member in Members(parameter.ContainingSymbol))
        {
            var parameters = member switch
            {
                IMethodSymbol method => method.Parameters,
                IPropertySymbol property => property.Parameters,
                _ => ImmutableArray<IParameterSymbol>.Empty,
            };
            if (parameter.Ordinal < parameters.Length)
            {
                yield return parameters[parameter.Ordinal];
            }
        }
    }

    /// <summary>
    /// Gets the methods, accessors, properties and indexers that a member overrides, at every level, and those of interfaces that it or an overridden member implements.
    /// </summary>
    internal static IEnumerable<ISymbol> Members(ISymbol member)
    {
        // A use of a generic method overrides and implements nothing: its declaration does.
        var current = member switch
        {
            IMethodSymbol { MethodKind: MethodKind.Ordinary or MethodKind.ExplicitInterfaceImplementation or MethodKind.PropertyGet or MethodKind.PropertySet } method => method.ConstructedFrom,
            IPropertySymbol => member,
            _ => null,
        };
        while (current is not null)
        {
            foreach (var implemented in Implemented(current))
            {
                yield return implemented;
            }

            current = Overridden(current);
            if (current is not null)
            {
                yield return current;
            }
        }
    }

    private static ISymbol? Overridden(ISymbol member)
    {
        return member switch
        {
            IMethodSymbol method => method.OverriddenMethod,
            IPropertySymbol property => property.OverriddenProperty,
            _ => null,
        };
    }

    private static IEnumerable<ISymbol> Implemented(ISymbol member)
    {
        switch (member)
        {
            case IMethodSymbol { ExplicitInterfaceImplementations: { IsEmpty: false } methods }:
                foreach (var method in methods)
                {
                    yield return method;
                }

                break;
            case IPropertySymbol { ExplicitInterfaceImplementations: { IsEmpty: false } properties }:
                foreach (var property in properties)
                {
                    yield return property;
                }

                break;

            // Only a public member of a class or struct implements an interface without naming it.
            case { DeclaredAccessibility: Accessibility.Public, ContainingType: { TypeKind: TypeKind.Class or TypeKind.Struct } containingType }:
                foreach (var @interface in containingType.AllInterfaces)
                {
                    foreach (var candidate in @interface.GetMembers(member.Name))
                    {
                        if (candidate.Kind == member.Kind &&
                            SymbolEqualityComparer.Default.Equals(containingType.FindImplementationForInterfaceMember(candidate), member))
                        {
                            yield return candidate;
                        }
                    }
                }

                break;
        }
    }
}
