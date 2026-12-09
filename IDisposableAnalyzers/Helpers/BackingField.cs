namespace IDisposableAnalyzers;

using Microsoft.CodeAnalysis;

internal static class BackingField
{
    /// <summary>
    /// Gets the property of a compiler-generated backing field, such as the field of an auto-property or the one the C# 14 field keyword refers to.
    /// </summary>
    /// <param name="symbol">The <see cref="ISymbol"/>.</param>
    /// <returns>The associated property if <paramref name="symbol"/> is a backing field, otherwise <paramref name="symbol"/>.</returns>
    internal static ISymbol MemberOf(ISymbol symbol)
    {
        return symbol is IFieldSymbol { IsImplicitlyDeclared: true, AssociatedSymbol: IPropertySymbol property }
            ? property
            : symbol;
    }
}
