namespace IDisposableAnalyzers.Test.IDISP017PreferUsingTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid
{
    [TestCase("_ = stream.DisposeAsync();")]
    [TestCase("await stream.DisposeAsync().AsTask();")]
    [TestCase("await Task.WhenAll(stream.DisposeAsync().AsTask());")]
    [TestCase("var task = stream.DisposeAsync(); await task;")]
    public static void DisposeAsyncNotAwaitedAsStatement(string statement)
    {
        var code = """
            namespace N;

            using System.IO;
            using System.Threading.Tasks;

            public sealed class C
            {
                public async Task M()
                {
                    var stream = File.OpenRead(string.Empty);
                    var b = stream.ReadByte();
                    _ = stream.DisposeAsync();
                }
            }
            """.AssertReplace("_ = stream.DisposeAsync();", statement);
        RoslynAssert.Valid(Analyzer, code);
    }

    [Test]
    public static void DisposeAsyncOfLocalReturnedInBranch()
    {
        var code = """
            namespace N;

            using System.IO;
            using System.Threading.Tasks;

            public sealed class C
            {
                public async Task<Stream?> M(bool condition)
                {
                    var stream = File.OpenRead(string.Empty);
                    if (condition)
                    {
                        return stream;
                    }

                    await stream.DisposeAsync();
                    return null;
                }
            }
            """;
        RoslynAssert.Valid(Analyzer, code);
    }
}
