namespace IDisposableAnalyzers.Test.IDISP006ImplementIDisposableTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid
{
    [TestCase("(Stream, int)", "List<(Stream, int)>", "list.First()")]
    [TestCase("Tuple<Stream, int>", "Dictionary<string, Tuple<Stream, int>>", "list.Values.Single()")]
    [TestCase("(Stream, int)", "Func<(Stream, int)>", "list()")]
    public static void TupleFieldFromTypeArgument(string type, string parameterType, string expression)
    {
        var code = """
            namespace N
            {
                using System;
                using System.Collections.Generic;
                using System.IO;
                using System.Linq;

                public class C
                {
                    private readonly (Stream, int) pair;

                    public C(List<(Stream, int)> list)
                    {
                        this.pair = list.First();
                    }

                    public long Length => this.pair.Item1.Length;

                    public static bool Any(IEnumerable<Func<int>> items) => items.Any();
                }
            }
            """.AssertReplace("(Stream, int) pair", $"{type} pair")
               .AssertReplace("List<(Stream, int)> list", $"{parameterType} list")
               .AssertReplace("list.First()", expression);
        RoslynAssert.Valid(Analyzer, code);
    }
}
