namespace IDisposableAnalyzers.Tests.Web.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static class Diagnostics
{
    private static readonly LocalDeclarationAnalyzer Analyzer = new();
    private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP001DisposeCreated);

    [TestCase("Results.Text(stream.Name)")]
    [TestCase("Results.File(stream.Name)")]
    [TestCase("File(stream)")]
    public static void ResultThatDoesNotOwnTheStream(string expression)
    {
        var code = """
            namespace N
            {
                using System.IO;
                using Microsoft.AspNetCore.Http;

                public static class C
                {
                    public static IResult M()
                    {
                        ↓var stream = System.IO.File.OpenRead("File.txt");
                        return EXPRESSION;
                    }

                    private static IResult File(Stream stream) => Results.Text(stream.ToString());
                }
            }
            """.AssertReplace("EXPRESSION", expression);
        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
    }
}
