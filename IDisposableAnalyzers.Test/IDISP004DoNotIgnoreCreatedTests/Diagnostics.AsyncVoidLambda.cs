namespace IDisposableAnalyzers.Test.IDISP004DoNotIgnoreCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    internal static class AsyncVoidLambda
    {
        private static readonly CreationAnalyzer Analyzer = new();
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP004DoNotIgnoreCreated);

        [TestCase("Action a = async () => await ↓CreateAsync();")]
        [TestCase("Action<int> a = async _ => await ↓CreateAsync();")]
        [TestCase("D d = async () => await ↓CreateAsync();")]
        [TestCase("Action a = async delegate { await ↓CreateAsync(); };")]
        [TestCase("Func<Task> f = async () => await ↓CreateAsync();")]
        [TestCase("Func<Task> f = async () => { await ↓CreateAsync(); };")]
        [TestCase("Func<ValueTask> f = async () => await ↓CreateAsync();")]
        public static void AwaitedCreationDiscardedByLambda(string statement)
        {
            var code = """
                namespace N
                {
                    using System;
                    using System.IO;
                    using System.Threading.Tasks;

                    public delegate void D();

                    public static class C
                    {
                        public static void M(string path)
                        {
                            Action a = async () => await ↓CreateAsync();
                            GC.KeepAlive(path);
                        }

                        private static async Task<Stream> CreateAsync()
                        {
                            await Task.Delay(1);
                            return File.OpenRead(string.Empty);
                        }
                    }
                }
                """.AssertReplace("Action a = async () => await ↓CreateAsync();", statement);

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }
    }
}
