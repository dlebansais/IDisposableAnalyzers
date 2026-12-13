namespace IDisposableAnalyzers.Test.IDISP004DoNotIgnoreCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    [TestCase("↓System.Text.Json.JsonDocument.Parse(text).RootElement.GetInt32()")]
    [TestCase("↓System.Text.Json.JsonDocument.Parse(text).RootElement.Clone()")]
    [TestCase("↓System.Drawing.Image.FromFile(text).Width")]
    public static void StaticFactory(string expression)
    {
        var code = """
            namespace N
            {
                public static class C
                {
                    public static object M(string text) => EXPRESSION;
                }
            }
            """.AssertReplace("EXPRESSION", expression);

        RoslynAssert.Diagnostics(new CreationAnalyzer(), ExpectedDiagnostic.Create(Descriptors.IDISP004DoNotIgnoreCreated), code);
    }
}
