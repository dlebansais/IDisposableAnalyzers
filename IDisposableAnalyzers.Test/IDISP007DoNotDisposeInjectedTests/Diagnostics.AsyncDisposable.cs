namespace IDisposableAnalyzers.Test.IDISP007DoNotDisposeInjectedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    internal static class AsyncDisposable
    {
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP007DoNotDisposeInjected);

        private const string AsyncOnlyCode = """
            namespace N;

            using System;
            using System.Threading.Tasks;

            public sealed class AsyncOnly : IAsyncDisposable
            {
                public ValueTask DisposeAsync() => ValueTask.CompletedTask;
            }
            """;

        [Test]
        public static void InjectedFieldDisposedInDisposeAsync()
        {
            var code = """
                namespace N;

                using System;
                using System.Threading.Tasks;

                public sealed class C : IAsyncDisposable
                {
                    private readonly AsyncOnly f;

                    public C(AsyncOnly f)
                    {
                        this.f = f;
                    }

                    public async ValueTask DisposeAsync()
                    {
                        await Task.Yield();
                        ↓await this.f.DisposeAsync();
                    }
                }
                """;

            RoslynAssert.Diagnostics(new DisposeCallAnalyzer(), ExpectedDiagnostic, AsyncOnlyCode, code);
        }

        [Test]
        public static void AwaitUsingParameter()
        {
            var code = """
                namespace N;

                using System.Threading.Tasks;

                public static class C
                {
                    public static async Task M(AsyncOnly x)
                    {
                        await using (↓x)
                        {
                            await Task.Yield();
                        }
                    }
                }
                """;

            RoslynAssert.Diagnostics(new UsingStatementAnalyzer(), ExpectedDiagnostic, AsyncOnlyCode, code);
        }
    }
}
