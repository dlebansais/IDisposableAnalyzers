namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    internal static class NullForgiving
    {
        private static readonly LocalDeclarationAnalyzer Analyzer = new();
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP001DisposeCreated);

        [Test]
        public static void LocalInitializedWithNullForgivingCreation()
        {
            var code = """
                namespace N
                {
                    using System.IO;

                    public static class C
                    {
                        public static long M(string path)
                        {
                            ↓var stream = OpenOrNull(path)!;
                            return stream.Length;
                        }

                        private static Stream? OpenOrNull(string path) => File.Exists(path) ? File.OpenRead(path) : null;
                    }
                }
                """;
            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }
    }
}
