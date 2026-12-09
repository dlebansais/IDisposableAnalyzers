namespace IDisposableAnalyzers.Test.IDISP002DisposeMemberTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid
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
    public static void AsyncOnlyFieldDisposedInDisposeAsync()
    {
        var code = """
            namespace N;

            using System;
            using System.Threading.Tasks;

            public sealed class C : IAsyncDisposable
            {
                private readonly AsyncOnly f = new AsyncOnly();

                public async ValueTask DisposeAsync()
                {
                    await this.f.DisposeAsync();
                }
            }
            """;

        RoslynAssert.Valid(Analyzer, AsyncOnlyCode, code);
    }

    [Test]
    public static void AsyncOnlyPropertyDisposedInDisposeAsync()
    {
        var code = """
            namespace N;

            using System;
            using System.Threading.Tasks;

            public sealed class C : IAsyncDisposable
            {
                public AsyncOnly P { get; } = new AsyncOnly();

                public ValueTask DisposeAsync() => this.P.DisposeAsync();
            }
            """;

        RoslynAssert.Valid(Analyzer, AsyncOnlyCode, code);
    }

    [Test]
    public static void AsyncOnlyFieldInClassImplementingBothDisposedInDisposeAsync()
    {
        var code = """
            namespace N;

            using System;
            using System.Threading.Tasks;

            public sealed class C : IDisposable, IAsyncDisposable
            {
                private readonly AsyncOnly f = new AsyncOnly();

                public void Dispose()
                {
                }

                public async ValueTask DisposeAsync()
                {
                    await this.f.DisposeAsync().ConfigureAwait(false);
                }
            }
            """;

        RoslynAssert.Valid(Analyzer, AsyncOnlyCode, code);
    }
}
