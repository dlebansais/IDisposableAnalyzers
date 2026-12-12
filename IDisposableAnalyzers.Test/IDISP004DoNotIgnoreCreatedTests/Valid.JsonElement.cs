namespace IDisposableAnalyzers.Test.IDISP004DoNotIgnoreCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid
{
    [TestCase("new List<string>([.. element.EnumerateObject().Select(x => x.Name)])")]
    [TestCase("element.EnumerateArray().Any()")]
    [TestCase("element.EnumerateArray().ToList()")]
    [TestCase("element.EnumerateArray().First().EnumerateObject().Count()")]
    [TestCase("new List<JsonElement>(element.EnumerateArray())")]
    [TestCase("string.Join(string.Empty, element.EnumerateArray())")]
    public static void JsonElementEnumerate(string expression)
    {
        var code = """
            namespace N
            {
                using System;
                using System.Collections.Generic;
                using System.Linq;
                using System.Text.Json;

                public static class C
                {
                    public static readonly Type[] Types = [typeof(List<int>), typeof(Enumerable), typeof(Console)];

                    public static object? M(JsonElement element) => EXPRESSION;
                }
            }
            """.AssertReplace("EXPRESSION", expression);
        RoslynAssert.Valid(Analyzer, code);
    }
}
