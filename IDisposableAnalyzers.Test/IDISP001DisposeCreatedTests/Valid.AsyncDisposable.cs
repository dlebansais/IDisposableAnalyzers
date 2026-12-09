namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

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

        public sealed class Both : IDisposable, IAsyncDisposable
        {
            public void Dispose()
            {
            }

            public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        }
        """;

    [TestCase("AsyncOnly")]
    [TestCase("Both")]
    public static void AsyncDisposableAwaitUsingDeclaration(string type)
    {
        var code = """
            namespace N;

            using System.Threading.Tasks;

            public static class C
            {
                public static async Task M()
                {
                    await using var x = new AsyncOnly();
                    await Task.Yield();
                }
            }
            """.AssertReplace("AsyncOnly", type);

        RoslynAssert.Valid(Analyzer, Descriptor, AsyncOnlyCode, code);
    }

    [Test]
    public static void AsyncDisposableAwaitUsingStatement()
    {
        var code = """
            namespace N;

            using System.Threading.Tasks;

            public static class C
            {
                public static async Task M()
                {
                    await using (var x = new AsyncOnly())
                    {
                        await Task.Yield();
                    }
                }
            }
            """;

        RoslynAssert.Valid(Analyzer, Descriptor, AsyncOnlyCode, code);
    }

    [Test]
    public static void AsyncDisposableDisposeAsyncAwaited()
    {
        var code = """
            namespace N;

            using System.Threading.Tasks;

            public static class C
            {
                public static async Task M()
                {
                    var x = new AsyncOnly();
                    await Task.Yield();
                    await x.DisposeAsync();
                }
            }
            """;

        RoslynAssert.Valid(Analyzer, Descriptor, AsyncOnlyCode, code);
    }

    [TestCase("_ = x.DisposeAsync();")]
    [TestCase("x.DisposeAsync();")]
    public static void AsyncDisposableDisposeAsyncNotAwaited(string statement)
    {
        var code = """
            namespace N;

            public static class C
            {
                public static void M()
                {
                    var x = new AsyncOnly();
                    _ = x.DisposeAsync();
                }
            }
            """.AssertReplace("_ = x.DisposeAsync();", statement);

        RoslynAssert.Valid(Analyzer, Descriptor, AsyncOnlyCode, code);
    }
}
