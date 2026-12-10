namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

// ReSharper disable once UnusedTypeParameter
internal static partial class Valid<T>
{
    [TestCase("await Task.FromResult(Cached)")]
    [TestCase("await ValueTask.FromResult(Cached)")]
    [TestCase("await ValueTask.FromResult<Stream>(Cached)")]
    [TestCase("await ValueTask.FromResult(Cached).ConfigureAwait(false)")]
    public static void LocalAssignedFromAsyncMethodAwaitingFromResultOfCachedField(string expression)
    {
        var code = """
            namespace N
            {
                using System.IO;
                using System.Threading.Tasks;

                public static class C
                {
                    private static readonly Stream Cached = File.OpenRead(string.Empty);

                    public static async Task<long> M()
                    {
                        var stream = await GetAsync();
                        return stream.Length;
                    }

                    private static async Task<Stream> GetAsync() => await ValueTask.FromResult(Cached);
                }
            }
            """.AssertReplace("await ValueTask.FromResult(Cached)", expression);
        RoslynAssert.Valid(Analyzer, code);
    }
}
