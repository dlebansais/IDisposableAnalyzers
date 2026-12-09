namespace IDisposableAnalyzers.Test.IDISP006ImplementIDisposableTests;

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

    // IDISP002 reports a member that DisposeAsync does not dispose.
    [TestCase("AsyncOnly")]
    [TestCase("Disposable")]
    public static void MemberNotDisposedInAsyncDisposableClass(string type)
    {
        var code = """
            namespace N;

            using System;
            using System.Threading.Tasks;

            public sealed class C : IAsyncDisposable
            {
                private readonly AsyncOnly f = new AsyncOnly();

                public ValueTask DisposeAsync() => ValueTask.CompletedTask;
            }
            """.AssertReplace("AsyncOnly", type);

        RoslynAssert.Valid(Analyzer, Descriptor, Disposable, AsyncOnlyCode, code);
    }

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

                public ValueTask DisposeAsync() => this.f.DisposeAsync();
            }
            """;

        RoslynAssert.Valid(Analyzer, AsyncOnlyCode, code);
    }
}
