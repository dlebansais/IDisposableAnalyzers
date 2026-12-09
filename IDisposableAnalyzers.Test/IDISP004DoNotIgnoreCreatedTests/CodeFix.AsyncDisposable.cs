namespace IDisposableAnalyzers.Test.IDISP004DoNotIgnoreCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class CodeFix
{
    internal static class AsyncDisposable
    {
        private static readonly AddUsingFix Fix = new();

        private const string AsyncOnlyCode = """
            namespace N;

            using System;
            using System.Threading.Tasks;

            public sealed class AsyncOnly : IAsyncDisposable
            {
                public static AsyncOnly Create() => new AsyncOnly();

                public ValueTask DisposeAsync() => ValueTask.CompletedTask;
            }
            """;

        [TestCase("new AsyncOnly()")]
        [TestCase("AsyncOnly.Create()")]
        public static void AwaitUsingToEndOfBlock(string expression)
        {
            var before = """
                namespace N;

                using System.Threading.Tasks;

                public static class C
                {
                    public static async Task M()
                    {
                        ↓new AsyncOnly();
                        await Task.Yield();
                    }
                }
                """.AssertReplace("new AsyncOnly()", expression);

            var after = """
                namespace N;

                using System.Threading.Tasks;

                public static class C
                {
                    public static async Task M()
                    {
                        await using (new AsyncOnly())
                        {
                            await Task.Yield();
                        }
                    }
                }
                """.AssertReplace("new AsyncOnly()", expression);

            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, [AsyncOnlyCode, before], after);
        }

        [Test]
        public static void NoFixInSyncMethod()
        {
            var code = """
                namespace N;

                public static class C
                {
                    public static void M()
                    {
                        ↓new AsyncOnly();
                    }
                }
                """;

            RoslynAssert.NoFix(Analyzer, Fix, ExpectedDiagnostic, [AsyncOnlyCode, code]);
        }

        [Test]
        public static void NoFixInLock()
        {
            var code = """
                namespace N;

                using System.Threading.Tasks;

                public sealed class C
                {
                    private readonly object gate = new();

                    public async Task M()
                    {
                        await Task.Yield();
                        lock (this.gate)
                        {
                            ↓new AsyncOnly();
                        }
                    }
                }
                """;

            RoslynAssert.NoFix(Analyzer, Fix, ExpectedDiagnostic, [AsyncOnlyCode, code]);
        }

        [Test]
        public static void NoFixAddToCompositeDisposable()
        {
            var code = """
                namespace N;

                internal sealed class C
                {
                    internal C()
                    {
                        ↓new AsyncOnly();
                    }
                }
                """;

            RoslynAssert.NoFix(Analyzer, new AddToCompositeDisposableFix(), ExpectedDiagnostic, [AsyncOnlyCode, code]);
        }
    }
}
