#nullable enable
namespace IDisposableAnalyzers.Test.OwnershipTransferTests;

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Threading;
using Gu.Roslyn.Asserts;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;
using NUnit.Framework;

// Gu.Roslyn.Asserts cannot give additional files to the analyzers: the code is compiled and analyzed here.
internal static class Analysis
{
    internal const string ConfigurationPath = "C:/Project/IDisposableAnalyzers.json";

    private static readonly ImmutableArray<DiagnosticAnalyzer> AllAnalyzers =
        typeof(KnownSymbols)
        .Assembly
        .GetTypes()
        .Where(t => !t.IsAbstract && typeof(DiagnosticAnalyzer).IsAssignableFrom(t))
        .Select(t => Activator.CreateInstance(t))
        .OfType<DiagnosticAnalyzer>()
        .ToImmutableArray();

    // The diagnostics of all analyzers, as "ID line" for the code and "ID file(line): message" for an additional file.
    internal static IReadOnlyList<string> Diagnostics(string code, string? json, string? library = null, string configurationPath = ConfigurationPath, bool messages = false)
    {
        var references = Settings.Default.MetadataReferences?.ToList() ?? [];
        if (library is not null)
        {
            references.Add(Compile("Library", library, references));
        }

        var compilation = CSharpCompilation.Create(
            "Project",
            [CSharpSyntaxTree.ParseText(code, path: "C.cs")],
            references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
        AssertNoErrors(compilation);

        var additionalFiles = json is null
            ? ImmutableArray<AdditionalText>.Empty
            : ImmutableArray.Create<AdditionalText>(new InMemoryAdditionalText(configurationPath, json));
        var diagnostics = compilation.WithAnalyzers(AllAnalyzers, new AnalyzerOptions(additionalFiles))
                                     .GetAnalyzerDiagnosticsAsync(CancellationToken.None)
                                     .GetAwaiter()
                                     .GetResult();
        return diagnostics.OrderBy(x => x.Location.GetLineSpan().Path, StringComparer.Ordinal)
                          .ThenBy(x => x.Location.GetLineSpan().StartLinePosition)
                          .Select(x => Format(x, messages))
                          .ToArray();
    }

    private static string Format(Diagnostic diagnostic, bool messages)
    {
        var span = diagnostic.Location.GetLineSpan();
        var line = span.StartLinePosition.Line + 1;
        return span.Path == "C.cs"
            ? messages ? $"{diagnostic.Id} {line}: {diagnostic.GetMessage(System.Globalization.CultureInfo.InvariantCulture)}" : $"{diagnostic.Id} {line}"
            : $"{diagnostic.Id} {Path.GetFileName(span.Path)}({line}): {diagnostic.GetMessage(System.Globalization.CultureInfo.InvariantCulture)}";
    }

    private static PortableExecutableReference Compile(string assemblyName, string code, IEnumerable<MetadataReference> references)
    {
        var compilation = CSharpCompilation.Create(
            assemblyName,
            [CSharpSyntaxTree.ParseText(code)],
            references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
        using var stream = new MemoryStream();
        var result = compilation.Emit(stream);
        Assert.That(result.Diagnostics.Where(x => x.Severity == DiagnosticSeverity.Error), Is.Empty);
        return MetadataReference.CreateFromImage(stream.ToArray());
    }

    private static void AssertNoErrors(CSharpCompilation compilation)
    {
        Assert.That(compilation.GetDiagnostics().Where(x => x.Severity == DiagnosticSeverity.Error).Select(x => x.ToString()), Is.Empty);
    }

    private sealed class InMemoryAdditionalText(string path, string text) : AdditionalText
    {
        public override string Path { get; } = path;

        public override SourceText GetText(CancellationToken cancellationToken = default) => SourceText.From(text);
    }
}
