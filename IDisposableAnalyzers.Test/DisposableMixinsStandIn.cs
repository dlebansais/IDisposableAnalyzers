namespace IDisposableAnalyzers.Test;

using System;
using System.IO;
using Gu.Roslyn.Asserts;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

// ReactiveUI 28 removed System.Reactive.Disposables.DisposableMixins and moved DisposeWith into an extension block.
// This binary stand-in keeps the DisposeWith extension method of older ReactiveUI versions, still used by their clients,
// without source the analyzers could read, like the method of the real assembly.
internal static class DisposableMixinsStandIn
{
    internal static readonly MetadataReference Reference = Compile();

    private static PortableExecutableReference Compile()
    {
        var syntaxTree = CSharpSyntaxTree.ParseText(@"
namespace System.Reactive.Disposables
{
    using System;

    public static class DisposableMixins
    {
        public static T DisposeWith<T>(this T item, CompositeDisposable compositeDisposable)
            where T : IDisposable
        {
            if (compositeDisposable is null)
            {
                throw new ArgumentNullException(nameof(compositeDisposable));
            }

            compositeDisposable.Add(item);
            return item;
        }
    }
}");
        var compilation = CSharpCompilation.Create(
            "ReactiveUI.DisposableMixins",
            [syntaxTree],
            Settings.Default.MetadataReferences,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        using var stream = new MemoryStream();
        var result = compilation.Emit(stream);
        if (!result.Success)
        {
            throw new InvalidOperationException($"The DisposableMixins stand-in does not compile: {string.Join(", ", result.Diagnostics)}");
        }

        // Unlike BinaryReference.Compile, give the reference a file path: Gu.Roslyn.Asserts merges in-memory references
        // without one, and this one, added to the default settings, would hide those that tests compile.
        return MetadataReference.CreateFromImage(stream.ToArray(), filePath: "ReactiveUI.DisposableMixins.dll");
    }
}
