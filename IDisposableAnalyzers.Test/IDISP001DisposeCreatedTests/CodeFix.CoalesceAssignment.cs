namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class CodeFix
{
    internal static class CoalesceAssignment
    {
        private static readonly AssignmentAnalyzer Analyzer = new();
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP001DisposeCreated);
        private static readonly AddUsingFix Fix = new();

        // The using statement would dispose a value that the caller owns.
        [Test]
        public static void NoFix()
        {
            var code = """
                namespace N
                {
                    using System.IO;

                    public static class C
                    {
                        public static void M(string path, Stream? stream = null)
                        {
                            ↓stream ??= File.OpenRead(path);
                            stream.Flush();
                        }
                    }
                }
                """;
            RoslynAssert.NoFix(Analyzer, Fix, ExpectedDiagnostic, code);
        }
    }
}
