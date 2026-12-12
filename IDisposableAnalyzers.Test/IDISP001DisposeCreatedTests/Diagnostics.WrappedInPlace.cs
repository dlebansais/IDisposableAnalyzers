namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    // The new value owns the previous one, but nothing disposes the new value.
    internal static class WrappedInPlace
    {
        private static readonly AssignmentAnalyzer Analyzer = new();
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP001DisposeCreated);

        [TestCase("↓stream = new GZipStream(stream, CompressionMode.Decompress);")]
        [TestCase("if (b) { ↓stream = new GZipStream(stream, CompressionMode.Decompress); }")]
        public static void NewValueNotDisposed(string statements)
        {
            var code = """
                namespace N;

                using System.IO;
                using System.IO.Compression;

                public static class C
                {
                    public static readonly System.Type Type = typeof(GZipStream);

                    public static int M(string path, bool b)
                    {
                        Stream stream = File.OpenRead(path);
                        STATEMENTS
                        return stream.ReadByte();
                    }
                }
                """.AssertReplace("STATEMENTS", statements);

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }
    }
}
