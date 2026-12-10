namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

// ReSharper disable once UnusedTypeParameter
internal static partial class Valid<T>
{
    [TestCase("var t = await f();", "t.Item1.Length")]
    [TestCase("var t = await vf();", "t.Item1.Length")]
    [TestCase("var (s, n) = await f();", "s.Length")]
    [TestCase("var t = await g();", "t.Length")]
    [TestCase("var t = ValueTuple.Create(stream, 1);", "t.Item1.Length")]
    [TestCase("var (s, n) = ValueTuple.Create(stream, 1);", "s.Length")]
    public static void TupleTakenFromAwaitedTypeArgumentOrValueTupleCreate(string statement, string use)
    {
        var code = """
            namespace N
            {
                using System;
                using System.IO;
                using System.Threading.Tasks;

                public static class C
                {
                    public static async Task M(Func<Task<(Stream, int)>> f, Func<Task<Stream>> g, Func<ValueTask<(Stream, int)>> vf, Stream stream)
                    {
                        var t = await f();
                        Console.WriteLine(t.Item1.Length);
                        GC.KeepAlive(g);
                        GC.KeepAlive(vf);
                        GC.KeepAlive(stream);
                    }
                }
            }
            """.AssertReplace("var t = await f();", statement)
               .AssertReplace("t.Item1.Length", use);
        RoslynAssert.Valid(Analyzer, code);
    }
}
