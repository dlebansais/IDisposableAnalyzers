namespace IDisposableAnalyzers.Test.IDISP011DontReturnDisposedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    [TestCase("using (stream) { } return ↓stream;")]
    [TestCase("using (stream) { stream.Flush(); } return ↓stream;")]
    public static void ReturnLocalDisposedByUsingExpression(string statements)
    {
        var code = """
            namespace N;

            using System.IO;

            public static class C
            {
                public static Stream? M(bool b)
                {
                    Stream stream = File.OpenRead(string.Empty);
                    STATEMENTS
                }
            }
            """.AssertReplace("STATEMENTS", statements);

        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
    }
}
