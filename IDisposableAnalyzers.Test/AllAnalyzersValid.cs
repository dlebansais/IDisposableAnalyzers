// ReSharper disable InconsistentNaming
namespace IDisposableAnalyzers.Test;

using System;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using Gu.Roslyn.AnalyzerExtensions;
using Gu.Roslyn.Asserts;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using NUnit.Framework;

internal static class AllAnalyzersValid
{
    private static readonly ImmutableArray<DiagnosticAnalyzer> AllAnalyzers =
        typeof(KnownSymbols)
        .Assembly
        .GetTypes()
        .Where(t => !t.IsAbstract && typeof(DiagnosticAnalyzer).IsAssignableFrom(t))
        .Select(t => (DiagnosticAnalyzer)Activator.CreateInstance(t))
        .ToImmutableArray();

    // The analyzer and code fix projects contain the source of Gu.Roslyn.Extensions, so they must not also reference the built assemblies.
    // Both are analyzed as one project, as they were before the code fixes moved to their own assembly.
    private static readonly Solution AnalyzersCode = WithCodeFixes(CodeFactory.CreateSolution(
        RepositoryProject.Find("IDisposableAnalyzers.csproj"),
        settings: Settings.Default
                          .WithCompilationOptions(x => x.WithSuppressedDiagnostics("CS1701"))
                          .WithMetadataReferences(Settings.Default.MetadataReferences.Where(x => x is not PortableExecutableReference { FilePath: { } path } ||
                                                                                                 !(path.EndsWith("IDisposableAnalyzers.dll", StringComparison.OrdinalIgnoreCase) ||
                                                                                                   path.EndsWith("IDisposableAnalyzers.CodeFixes.dll", StringComparison.OrdinalIgnoreCase))))));

    // ReSharper disable once InconsistentNaming
    private static readonly Solution ValidCode = CodeFactory.CreateSolution(
        RepositoryProject.Find("ValidCode.csproj"),
        settings: Settings.Default.WithCompilationOptions(x => x.WithSuppressedDiagnostics("CS1701")));

    private static IDisposable cacheTransaction;

    [OneTimeSetUp]
    public static void OneTimeSetUp()
    {
        // The cache will be enabled when running in VS.
        // It speeds up the tests and makes them more realistic
        cacheTransaction = SyntaxTreeCache<SemanticModel>.Begin(null);
    }

    [OneTimeTearDown]
    public static void OneTimeTearDown()
    {
        cacheTransaction.Dispose();
    }

    [Test]
    public static void NotEmpty()
    {
        Assert.That(AllAnalyzers, Is.Not.Empty);
    }

    [TestCaseSource(nameof(AllAnalyzers))]
    public static void AnalyzersProject(DiagnosticAnalyzer analyzer)
    {
        RoslynAssert.Valid(analyzer, AnalyzersCode);
    }

    [TestCaseSource(nameof(AllAnalyzers))]
    public static void ValidCodeProject(DiagnosticAnalyzer analyzer)
    {
        RoslynAssert.Valid(analyzer, ValidCode);
    }

    [TestCaseSource(nameof(AllAnalyzers))]
    public static void WithSyntaxErrors(DiagnosticAnalyzer analyzer)
    {
        var code = @"
namespace N
{
    using System;
    using System.IO;

    public class C : SyntaxError
    {
        private readonly Stream stream = File.SyntaxError(string.Empty);
        private bool disposed;

        protected override void Dispose(bool disposing)
        {
            if (this.syntaxError)
            {
                return;
            }

            this.disposed = true;
            if (disposing)
            {
                this.stream.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}";
        RoslynAssert.NoAnalyzerDiagnostics(analyzer, code);
    }

    private static Solution WithCodeFixes(Solution solution)
    {
        string directory = RepositoryProject.Find("IDisposableAnalyzers.CodeFixes.csproj").DirectoryName;
        Project project = solution.Projects.Single();

        // AssemblyAttributes.cs is skipped because the analyzer project has its own assembly attributes.
        foreach (string file in Directory.EnumerateFiles(directory, "*.cs", SearchOption.AllDirectories)
                                         .Where(x => !x.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal) &&
                                                     !x.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal) &&
                                                     Path.GetFileName(x) != "AssemblyAttributes.cs"))
        {
            project = project.AddDocument(Path.GetFileName(file), File.ReadAllText(file), filePath: file).Project;
        }

        return project.Solution;
    }
}
