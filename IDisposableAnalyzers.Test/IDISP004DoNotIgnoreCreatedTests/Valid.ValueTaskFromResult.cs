namespace IDisposableAnalyzers.Test.IDISP004DoNotIgnoreCreatedTests;

using Gu.Roslyn.Asserts;

using NUnit.Framework;

internal static partial class Valid
{
    [TestCase("ValueTask.FromResult(File.OpenRead(path))")]
    [TestCase("ValueTask.FromResult<FileStream>(File.OpenRead(path))")]
    [TestCase("new ValueTask<FileStream>(File.OpenRead(path))")]
    public static void ReturnedInValueTask(string expression)
    {
        var code = """
            namespace N
            {
                using System.IO;
                using System.Threading.Tasks;

                public static class C
                {
                    public static ValueTask<FileStream> M(string path) => ValueTask.FromResult(File.OpenRead(path));
                }
            }
            """.AssertReplace("ValueTask.FromResult(File.OpenRead(path))", expression);
        RoslynAssert.Valid(Analyzer, code);
    }
}
