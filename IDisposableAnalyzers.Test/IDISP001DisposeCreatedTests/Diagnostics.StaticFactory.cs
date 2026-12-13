namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    // A static method of a library that returns its own type, with a name that tells that it makes the value from something else.
    [TestCase("System.Text.Json.JsonDocument.Parse(text)")]
    [TestCase("System.Drawing.Image.FromFile(text)")]
    [TestCase("System.Drawing.Icon.FromHandle(System.IntPtr.Zero)")]
    [TestCase("System.Reflection.Metadata.MetadataReaderProvider.FromPortablePdbStream(System.IO.Stream.Null)")]
    public static void StaticFactory(string expression)
    {
        var code = """
            namespace N
            {
                public static class C
                {
                    public static string? M(string text)
                    {
                        ↓var value = EXPRESSION;
                        return value.ToString() + text;
                    }
                }
            }
            """.AssertReplace("EXPRESSION", expression);

        RoslynAssert.Diagnostics(new LocalDeclarationAnalyzer(), ExpectedDiagnostic.Create(Descriptors.IDISP001DisposeCreated), code);
    }
}
