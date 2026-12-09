namespace IDisposableAnalyzers.Test.IDISP003DisposeBeforeReassigningTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid<T>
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
    public static void AsyncOnlyFieldDisposedBeforeReassigning()
    {
        var code = """
            namespace N;

            using System;
            using System.Threading.Tasks;

            public sealed class C : IAsyncDisposable
            {
                private AsyncOnly f = new AsyncOnly();

                public async Task ResetAsync()
                {
                    await this.f.DisposeAsync();
                    this.f = new AsyncOnly();
                }

                public ValueTask DisposeAsync() => this.f.DisposeAsync();
            }
            """;

        RoslynAssert.Valid(Analyzer, Descriptor, AsyncOnlyCode, code);
    }
}
