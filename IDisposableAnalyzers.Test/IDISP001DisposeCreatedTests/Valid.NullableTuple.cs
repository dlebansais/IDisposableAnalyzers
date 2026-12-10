namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid<T>
{
    [TestCase("pair.Value.Item1.Dispose();")]
    [TestCase("pair.Value.Reader.Dispose();")]
    [TestCase("(pair.Value.Item1 as System.IDisposable).Dispose();")]
    public static void NullableTupleElementDisposedThroughValue(string statement)
    {
        var code = """
            namespace N
            {
                using System.IO;

                public static class C
                {
                    public static void M(string file)
                    {
                        (Stream Reader, int Count)? pair = (File.OpenRead(file), 1);
                        pair.Value.Item1.Dispose();
                    }
                }
            }
            """.AssertReplace("pair.Value.Item1.Dispose();", statement);
        RoslynAssert.Valid(Analyzer, code);
    }

    [TestCase("var v = pair.Value; v.Item1.Dispose();")]
    [TestCase("pair.GetValueOrDefault().Item1.Dispose();")]
    [TestCase("pair!.Value.Item1.Dispose();")]
    [TestCase("pair!.Value.Reader.Dispose();")]
    [TestCase("(pair!).Value.Item1.Dispose();")]
    public static void NullableTupleElementDisposedThroughCopyOrCall(string statement)
    {
        var code = """
            namespace N
            {
                using System.IO;

                public static class C
                {
                    public static void M(string file)
                    {
                        (Stream Reader, int Count)? pair = (File.OpenRead(file), 1);
                        pair.Value.Item1.Dispose();
                    }
                }
            }
            """.AssertReplace("pair.Value.Item1.Dispose();", statement);
        RoslynAssert.Valid(Analyzer, code);
    }
}
