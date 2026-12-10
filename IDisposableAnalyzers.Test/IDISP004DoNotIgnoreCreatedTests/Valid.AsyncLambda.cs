namespace IDisposableAnalyzers.Test.IDISP004DoNotIgnoreCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid
{
    internal static class AsyncLambda
    {
        [TestCase("Func<Task<Stream>> f = async () => await CreateAsync();")]
        [TestCase("Func<ValueTask<Stream>> f = async () => await CreateAsync();")]
        [TestCase("Func<Task<Stream>> f = async () => { return await CreateAsync(); };")]
        public static void AwaitedCreationReturnedByLambda(string statement)
        {
            var code = """
                namespace N
                {
                    using System;
                    using System.IO;
                    using System.Threading.Tasks;

                    public static class C
                    {
                        public static void M(string path)
                        {
                            Func<Task<Stream>> f = async () => await CreateAsync();
                            GC.KeepAlive(path);
                        }

                        private static async Task<Stream> CreateAsync()
                        {
                            await Task.Delay(1);
                            return File.OpenRead(string.Empty);
                        }
                    }
                }
                """.AssertReplace("Func<Task<Stream>> f = async () => await CreateAsync();", statement);

            RoslynAssert.Valid(Analyzer, code);
        }
    }
}
