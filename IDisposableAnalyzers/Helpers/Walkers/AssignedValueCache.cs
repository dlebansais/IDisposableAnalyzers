namespace IDisposableAnalyzers;

using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Runtime.CompilerServices;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

/// <summary>
/// The values found by <see cref="AssignedValueWalker"/>. The analyzers look up the same symbols many times when methods use the values of each other.
/// </summary>
internal static class AssignedValueCache
{
    private static readonly ConditionalWeakTable<Compilation, ConcurrentDictionary<(ISymbol Symbol, SyntaxNode Location), ImmutableArray<ExpressionSyntax>>> Caches = new();

    internal static bool TryGet(Compilation compilation, ISymbol symbol, SyntaxNode location, out ImmutableArray<ExpressionSyntax> values)
    {
        return GetCache(compilation).TryGetValue((symbol, location), out values);
    }

    internal static void Add(Compilation compilation, ISymbol symbol, SyntaxNode location, IReadOnlyList<ExpressionSyntax> values)
    {
        _ = GetCache(compilation).TryAdd((symbol, location), ImmutableArray.CreateRange(values));
    }

    private static ConcurrentDictionary<(ISymbol Symbol, SyntaxNode Location), ImmutableArray<ExpressionSyntax>> GetCache(Compilation compilation)
    {
        return Caches.GetValue(compilation, _ => new ConcurrentDictionary<(ISymbol Symbol, SyntaxNode Location), ImmutableArray<ExpressionSyntax>>(KeyComparer.Default));
    }

    private sealed class KeyComparer : IEqualityComparer<(ISymbol Symbol, SyntaxNode Location)>
    {
        internal static readonly KeyComparer Default = new();

        public bool Equals((ISymbol Symbol, SyntaxNode Location) x, (ISymbol Symbol, SyntaxNode Location) y)
        {
            return x.Location == y.Location &&
                   SymbolEqualityComparer.Default.Equals(x.Symbol, y.Symbol);
        }

        public int GetHashCode((ISymbol Symbol, SyntaxNode Location) obj)
        {
            return (obj.Location.GetHashCode() * 397) ^ SymbolEqualityComparer.Default.GetHashCode(obj.Symbol);
        }
    }
}
