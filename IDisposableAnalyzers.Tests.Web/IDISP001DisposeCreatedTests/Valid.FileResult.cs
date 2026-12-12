namespace IDisposableAnalyzers.Tests.Web.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid<T>
{
    // https://github.com/DotNetAnalyzers/IDisposableAnalyzers/issues/586
    [TestCase("Results.Stream(stream, \"text/plain\")")]
    [TestCase("Results.File(stream, \"text/plain\")")]
    [TestCase("TypedResults.Stream(stream, \"text/plain\")")]
    [TestCase("TypedResults.File(stream, \"text/plain\")")]
    [TestCase("TypedResults.File(fileDownloadName: \"File.txt\", fileStream: stream)")]
    public static void MinimalApiFileResult(string expression)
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
                        var stream = File.OpenRead("File.txt");
                        return EXPRESSION;
                    }
                }
            }
            """.AssertReplace("EXPRESSION", expression);
        RoslynAssert.Valid(Analyzer, code);
    }

    // https://github.com/DotNetAnalyzers/IDisposableAnalyzers/issues/535
    [TestCase("Microsoft.AspNetCore.Mvc.ControllerBase", "this.File(stream, \"text/plain\")")]
    [TestCase("Microsoft.AspNetCore.Mvc.Controller", "this.File(stream, \"text/plain\", \"File.txt\")")]
    [TestCase("Microsoft.AspNetCore.Mvc.ControllerBase", "new FileStreamResult(stream, \"text/plain\")")]
    [TestCase("Microsoft.AspNetCore.Mvc.ControllerBase", "new FileStreamResult(stream, \"text/plain\") { FileDownloadName = \"File.txt\" }")]
    [TestCase("Microsoft.AspNetCore.Mvc.RazorPages.PageModel", "this.File(stream, \"text/plain\")")]
    public static void MvcFileResult(string baseType, string expression)
    {
        var code = """
            namespace N
            {
                using Microsoft.AspNetCore.Mvc;

                public class C : BASE
                {
                    public IActionResult M()
                    {
                        var stream = System.IO.File.OpenRead("File.txt");
                        return EXPRESSION;
                    }
                }
            }
            """.AssertReplace("BASE", baseType)
               .AssertReplace("EXPRESSION", expression);
        RoslynAssert.Valid(Analyzer, code);
    }
}
