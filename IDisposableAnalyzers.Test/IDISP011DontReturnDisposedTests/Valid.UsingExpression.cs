namespace IDisposableAnalyzers.Test.IDISP011DontReturnDisposedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid
{
    [TestCase("if (b) { using (stream) { } return null; } return stream;")]
    [TestCase("using (stream) { } stream = File.OpenRead(string.Empty); return stream;")]
    public static void ReturnLocalNotDisposedByUsingExpression(string statements)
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

        RoslynAssert.Valid(Analyzer, code);
    }
}
