namespace IDisposableAnalyzers;

using System;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

/// <summary>
/// An entry of ownership_transfer_options: the parameter of a constructor or method that takes ownership of the instance passed to it.
/// </summary>
internal sealed class OwnershipTransferOption
{
    // An entry written for a library without nullable annotations keeps matching when the library adds them.
    private static readonly SymbolDisplayFormat WithoutNullableReferenceTypeModifier = SymbolDisplayFormat.CSharpErrorMessageFormat.RemoveMiscellaneousOptions(SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier);

    internal OwnershipTransferOption(int parameter, string symbol, string type, string @namespace, string assembly, TextSpan span, TextSpan assemblySpan)
    {
        this.Parameter = parameter;
        this.Symbol = symbol;
        this.Type = type;
        this.Namespace = @namespace;
        this.Assembly = assembly;
        this.Span = span;
        this.AssemblySpan = assemblySpan;
    }

    internal enum MatchKind
    {
        None,
        AllButAssembly,
        Full,
    }

    /// <summary>
    /// Gets the index of the parameter, 0 for the first one.
    /// </summary>
    internal int Parameter { get; }

    /// <summary>
    /// Gets the constructor or method as Roslyn displays it, such as N.B.B(N.A).
    /// </summary>
    internal string Symbol { get; }

    /// <summary>
    /// Gets the name of the containing type, without namespace.
    /// </summary>
    internal string Type { get; }

    internal string Namespace { get; }

    /// <summary>
    /// Gets the start of the name of the containing assembly.
    /// </summary>
    internal string Assembly { get; }

    internal TextSpan Span { get; }

    internal TextSpan AssemblySpan { get; }

    /// <summary>
    /// Compares the option with the parameter at an index of a constructor, method or indexer.
    /// The comparisons are those of the first version of the feature, so that its files keep working:
    /// - spaces after commas in the symbol are ignored, and the symbol may omit the ? of nullable reference types.
    /// - the namespace only has to end with the last segment of the real namespace.
    /// - the assembly name only has to start with the configured value.
    /// </summary>
    /// <param name="ordinal">The index of the parameter.</param>
    /// <param name="member">The constructor, method or indexer.</param>
    /// <returns>Whether everything matches, everything but the assembly, or not.</returns>
    internal MatchKind Match(int ordinal, ISymbol member)
    {
        if (this.Parameter != ordinal ||
            member.ContainingType is not { } containingType ||
            this.Type != containingType.Name ||
            !this.Namespace.EndsWith(member.ContainingNamespace?.Name ?? string.Empty, StringComparison.Ordinal) ||
            !IsSymbolMatch(Normalize(this.Symbol), member))
        {
            return MatchKind.None;
        }

        return member.ContainingAssembly is { } assembly &&
               assembly.Name.StartsWith(this.Assembly, StringComparison.Ordinal)
                   ? MatchKind.Full
                   : MatchKind.AllButAssembly;

        static string Normalize(string text) => text.Replace(", ", ",");

        // The documented form of a setter, N.C.P.set, also names an init accessor, which the compiler displays as N.C.P.init.
        static bool IsSymbolMatch(string symbol, ISymbol member) => IsDisplayMatch(symbol, member) ||
                                                                     (member is IMethodSymbol { MethodKind: MethodKind.PropertySet, IsInitOnly: true } &&
                                                                      symbol.EndsWith(".set", StringComparison.Ordinal) &&
                                                                      IsDisplayMatch($"{symbol.Substring(0, symbol.Length - ".set".Length)}.init", member));

        static bool IsDisplayMatch(string symbol, ISymbol member) => symbol == Normalize(member.ToDisplayString()) ||
                                                                      symbol == Normalize(member.ToDisplayString(WithoutNullableReferenceTypeModifier));
    }
}
