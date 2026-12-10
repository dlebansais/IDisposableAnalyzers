namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid<T>
{
    [TestCase("if (pair is (Stream s, _)) { s.Dispose(); }")]
    [TestCase("if (pair is (var s, _)) { s.Dispose(); }")]
    [TestCase("if (pair is var copy) { copy.Item1.Dispose(); }")]
    [TestCase("if (pair is { Item1: { } s }) { s.Dispose(); }")]
    [TestCase("switch (pair) { case (Stream s, _): s.Dispose(); break; }")]
    [TestCase("var stream = pair switch { (Stream s, _) => s, }; stream.Dispose();")]
    public static void TupleElementDisposedThroughPattern(string statement)
    {
        var code = """
            namespace N
            {
                using System.IO;

                public static class C
                {
                    public static void M(string file)
                    {
                        var pair = (File.OpenRead(file), 1);
                        if (pair is (Stream s, _)) { s.Dispose(); }
                    }
                }
            }
            """.AssertReplace("if (pair is (Stream s, _)) { s.Dispose(); }", statement);
        RoslynAssert.Valid(Analyzer, code);
    }
}
