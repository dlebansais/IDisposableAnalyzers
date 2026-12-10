namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

// ReSharper disable once UnusedTypeParameter
internal static partial class Valid<T>
{
    [TestCase("ValueTask.FromResult<Stream>(stream)")]
    [TestCase("ValueTask.FromResult((Stream)stream)")]
    [TestCase("new ValueTask<Stream>(stream)")]
    public static void ReturnedInValueTask(string expression)
    {
        var code = """
            namespace N
            {
                using System.IO;
                using System.Threading.Tasks;

                public static class C
                {
                    public static ValueTask<Stream> M(string path)
                    {
                        var stream = File.OpenRead(path);
                        return ValueTask.FromResult<Stream>(stream);
                    }
                }
            }
            """.AssertReplace("ValueTask.FromResult<Stream>(stream)", expression);
        RoslynAssert.Valid(Analyzer, code);
    }
}
