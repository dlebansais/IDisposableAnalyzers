namespace IDisposableAnalyzers.Test.IDISP011DontReturnDisposedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    [Test]
    public static void ReturnClosedStream()
    {
        var code = """
            namespace N
            {
                using System.IO;

                public static class C
                {
                    public static Stream M(string path)
                    {
                        var stream = File.OpenRead(path);
                        stream.Close();
                        return ↓stream;
                    }
                }
            }
            """;

        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
    }
}
