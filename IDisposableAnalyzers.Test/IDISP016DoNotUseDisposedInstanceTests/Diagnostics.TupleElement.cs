namespace IDisposableAnalyzers.Test.IDISP016DoNotUseDisposedInstanceTests;

using System.Collections.Immutable;
using System.Linq;
using Gu.Roslyn.Asserts;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using NUnit.Framework;

internal static partial class Diagnostics
{
    internal static class TupleElement
    {
        private static readonly DisposeCallAnalyzer Analyzer = new();
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP016DoNotUseDisposedInstance);

        [TestCase("var pair = (File.OpenRead(fileName), 1);", "pair.Item1.Dispose();", "_ = pair.Item1.Length;")]
        [TestCase("var pair = (File.OpenRead(fileName), 1);", "pair.Item1.Dispose();", "pair.Item1.Dispose();")]
        [TestCase("var pair = (File.OpenRead(fileName), 1);", "pair.Item1?.Dispose();", "pair.Item1?.Dispose();")]
        [TestCase("var pair = (File.OpenRead(fileName), 1);", "(pair.Item1).Dispose();", "_ = pair.Item1.Length;")]
        [TestCase("var pair = (Stream: File.OpenRead(fileName), Count: 1);", "pair.Stream.Dispose();", "_ = pair.Item1.Length;")]
        [TestCase("var pair = System.Tuple.Create(File.OpenRead(fileName), 1);", "pair.Item1.Dispose();", "_ = pair.Item1.Length;")]
        [TestCase("(Stream, int)? pair = (File.OpenRead(fileName), 1);", "pair.Value.Item1.Dispose();", "_ = pair.Value.Item1.Length;")]
        [TestCase("(Stream, int)? pair = (File.OpenRead(fileName), 1);", "pair!.Value.Item1.Dispose();", "_ = pair!.Value.Item1.Length;")]
        [TestCase("(Stream, int)? pair = (File.OpenRead(fileName), 1);", "pair.GetValueOrDefault().Item1.Dispose();", "_ = pair.GetValueOrDefault().Item1.Length;")]
        [TestCase("(Stream, int)? pair = (File.OpenRead(fileName), 1);", "pair.Value.Item1.Dispose();", "_ = (pair).GetValueOrDefault().Item1.Length;")]
        public static void UsedAfterDispose(string declaration, string dispose, string use)
        {
            var code = """
                #nullable enable
                namespace N
                {
                    using System.IO;

                    public static class C
                    {
                        public static void M(string fileName)
                        {
                            var pair = (File.OpenRead(fileName), 1);
                            ↓pair.Item1.Dispose();
                            _ = pair.Item1.Length;
                        }
                    }
                }
                """.AssertReplace("var pair = (File.OpenRead(fileName), 1);", declaration)
                   .AssertReplace("pair.Item1.Dispose();", dispose)
                   .AssertReplace("_ = pair.Item1.Length;", use);

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }

        [Test]
        public static void ElementReplacedByRefIsNotUsedAfter()
        {
            var code = """
                namespace N
                {
                    using System.IO;
                    using System.Threading;

                    public static class C
                    {
                        public static void M(string fileName)
                        {
                            var pair = (File.OpenRead(fileName), 1);
                            pair.Item1.Dispose();
                            Interlocked.Exchange(ref pair.Item1, File.OpenRead(fileName));
                            _ = pair.Item1.Length;
                        }
                    }
                }
                """;

            // Like a local passed by ref, the ref argument reads the disposed element, but the later read sees the new instance.
            var compilation = CSharpCompilation.Create(
                "N",
                [CSharpSyntaxTree.ParseText(code)],
                Settings.Default.MetadataReferences,
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
            var diagnostics = compilation.WithAnalyzers(ImmutableArray.Create<DiagnosticAnalyzer>(Analyzer))
                                         .GetAnalyzerDiagnosticsAsync()
                                         .GetAwaiter()
                                         .GetResult();
            var uses = diagnostics.Where(x => x.Id == Descriptors.IDISP016DoNotUseDisposedInstance.Id)
                                  .SelectMany(x => x.AdditionalLocations)
                                  .Select(x => x.GetLineSpan().StartLinePosition.Line + 1)
                                  .ToArray();
            Assert.That(uses, Has.Length.EqualTo(1).And.All.EqualTo(12));
        }
    }
}
