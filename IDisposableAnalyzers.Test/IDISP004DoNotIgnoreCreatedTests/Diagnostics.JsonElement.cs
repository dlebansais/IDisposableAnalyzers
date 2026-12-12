namespace IDisposableAnalyzers.Test.IDISP004DoNotIgnoreCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    [TestCase("JsonSerializer.Deserialize<JsonElement>(↓System.IO.File.OpenRead(string.Empty)).EnumerateArray().Any()")]
    [TestCase("↓element.EnumerateArray().ToList().GetEnumerator().Current")]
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
        RoslynAssert.Diagnostics(new CreationAnalyzer(), ExpectedDiagnostic.Create(Descriptors.IDISP004DoNotIgnoreCreated), code);
    }
}
