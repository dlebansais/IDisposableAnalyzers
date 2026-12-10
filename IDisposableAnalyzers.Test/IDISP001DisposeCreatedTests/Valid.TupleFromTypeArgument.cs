namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

// ReSharper disable once UnusedTypeParameter
internal static partial class Valid<T>
{
    [TestCase("var t = list.First();", "t.Item1.Length")]
    [TestCase("var (stream, count) = list.First();", "stream.Length")]
    [TestCase("var (stream, count) = f();", "stream.Length")]
    [TestCase("var t = f.Invoke();", "t.Item1.Length")]
    [TestCase("var t = map.Values.Single();", "t.Item1.Length")]
    [TestCase("var (stream, count) = map.Values.Single();", "stream.Length")]
    public static void TupleTakenFromTypeArgument(string statement, string use)
    {
        var code = """
            namespace N
            {
                using System;
                using System.Collections.Generic;
                using System.IO;
                using System.Linq;

                public static class C
                {
                    public static void M(List<(Stream, int)> list, Func<(Stream, int)> f, Dictionary<string, Tuple<Stream, int>> map)
                    {
                        var t = list.First();
                        Console.WriteLine(t.Item1.Length);
                    }

                    public static bool Any(IEnumerable<Func<int>> items) => items.Any();
                }
            }
            """.AssertReplace("var t = list.First();", statement)
               .AssertReplace("t.Item1.Length", use);
        RoslynAssert.Valid(Analyzer, code);
    }
}
