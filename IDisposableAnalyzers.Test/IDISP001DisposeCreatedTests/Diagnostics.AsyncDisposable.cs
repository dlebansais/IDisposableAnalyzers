namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    internal static class AsyncDisposable
    {
        private static readonly LocalDeclarationAnalyzer Analyzer = new();
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP001DisposeCreated);

        private const string AsyncOnlyCode = """
            namespace N;

            using System;
            using System.Threading.Tasks;

            public sealed class AsyncOnly : IAsyncDisposable
            {
                public static AsyncOnly Create() => new AsyncOnly();

                public static IAsyncDisposable CreateInterface() => new AsyncOnly();

                public ValueTask DisposeAsync() => ValueTask.CompletedTask;
            }

            public class AsyncBase : IAsyncDisposable
            {
                public static AsyncBase Create() => new AsyncBase();

                public async ValueTask DisposeAsync()
                {
                    await this.DisposeAsyncCore();
                    GC.SuppressFinalize(this);
                }

                protected virtual ValueTask DisposeAsyncCore() => ValueTask.CompletedTask;
            }

            public sealed class Both : IDisposable, IAsyncDisposable
            {
                public void Dispose()
                {
                }

                public ValueTask DisposeAsync() => ValueTask.CompletedTask;
            }
            """;

        [TestCase("new AsyncOnly()")]
        [TestCase("AsyncOnly.Create()")]
        [TestCase("new AsyncBase()")]
        [TestCase("AsyncBase.Create()")]
        [TestCase("new Both()")]
        public static void LocalNeverDisposed(string expression)
        {
            var code = """
                namespace N;

                using System.Threading.Tasks;

                public static class C
                {
                    public static async Task M()
                    {
                        ↓var x = new AsyncOnly();
                        await Task.Yield();
                    }
                }
                """.AssertReplace("new AsyncOnly()", expression);

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, AsyncOnlyCode, code);
        }

        [Test]
        public static void InterfaceFromFactoryNeverDisposed()
        {
            var code = """
                namespace N;

                using System;
                using System.Threading.Tasks;

                public static class C
                {
                    public static async Task M()
                    {
                        ↓IAsyncDisposable x = AsyncOnly.CreateInterface();
                        await Task.Yield();
                    }
                }
                """;

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, AsyncOnlyCode, code);
        }

        [Test]
        public static void LocalNeverDisposedInSyncMethod()
        {
            var code = """
                namespace N;

                public static class C
                {
                    public static void M()
                    {
                        ↓var x = new AsyncOnly();
                    }
                }
                """;

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, AsyncOnlyCode, code);
        }
    }
}
