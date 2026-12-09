namespace IDisposableAnalyzers.Test.IDISP008DoNotMixInjectedAndCreatedForMemberTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    internal static class AsyncDisposable
    {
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
        public static void FieldInjectedAndCreated()
        {
            var code = """
                namespace N;

                using System;
                using System.Threading.Tasks;

                public sealed class C : IAsyncDisposable
                {
                    ↓private readonly AsyncOnly f;

                    public C()
                    {
                        this.f = new AsyncOnly();
                    }

                    public C(AsyncOnly f)
                    {
                        this.f = f;
                    }

                    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
                }
                """;

            RoslynAssert.Diagnostics(new FieldAndPropertyDeclarationAnalyzer(), ExpectedDiagnostic, AsyncOnlyCode, code);
        }
    }
}
