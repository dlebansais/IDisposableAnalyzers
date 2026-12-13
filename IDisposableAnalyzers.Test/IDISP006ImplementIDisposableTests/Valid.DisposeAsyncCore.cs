namespace IDisposableAnalyzers.Test.IDISP006ImplementIDisposableTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid
{
    private const string AsyncBaseCode = """
        namespace N;

        using System;
        using System.Threading.Tasks;

        public class AsyncBase : IAsyncDisposable
        {
            private readonly AsyncOnly first = new AsyncOnly();

            public async ValueTask DisposeAsync()
            {
                await this.DisposeAsyncCore().ConfigureAwait(false);
                GC.SuppressFinalize(this);
            }

            protected virtual async ValueTask DisposeAsyncCore() => await this.first.DisposeAsync().ConfigureAwait(false);
        }
        """;

    private const string BothBaseCode = """
        namespace N;

        using System;
        using System.Threading.Tasks;

        public class BothBase : IDisposable, IAsyncDisposable
        {
            public void Dispose()
            {
                this.Dispose(true);
                GC.SuppressFinalize(this);
            }

            public async ValueTask DisposeAsync()
            {
                await this.DisposeAsyncCore().ConfigureAwait(false);
                this.Dispose(false);
                GC.SuppressFinalize(this);
            }

            protected virtual void Dispose(bool disposing)
            {
            }

            protected virtual ValueTask DisposeAsyncCore() => default;
        }
        """;

    [Test]
    public static void AsyncOnlyFieldDisposedInOverrideOfDisposeAsyncCore()
    {
        var code = """
            namespace N;

            using System.Threading.Tasks;

            public class C : AsyncBase
            {
                private readonly AsyncOnly f = new AsyncOnly();

                protected override async ValueTask DisposeAsyncCore()
                {
                    await this.f.DisposeAsync().ConfigureAwait(false);
                    await base.DisposeAsyncCore().ConfigureAwait(false);
                }
            }
            """;

        RoslynAssert.Valid(Analyzer, AsyncOnlyCode, AsyncBaseCode, code);
    }

    [Test]
    public static void AsyncOnlyFieldDisposedInOverrideOfDisposeAsyncCoreWhenBaseImplementsBoth()
    {
        var code = """
            namespace N;

            using System.Threading.Tasks;

            public class C : BothBase
            {
                private readonly AsyncOnly f = new AsyncOnly();

                protected override async ValueTask DisposeAsyncCore()
                {
                    await this.f.DisposeAsync().ConfigureAwait(false);
                    await base.DisposeAsyncCore().ConfigureAwait(false);
                }
            }
            """;

        RoslynAssert.Valid(Analyzer, AsyncOnlyCode, BothBaseCode, code);
    }

    [Test]
    public static void DisposableFieldDisposedInOverrideOfDisposeAsyncCore()
    {
        var code = """
            namespace N;

            using System.Threading.Tasks;

            public class C : AsyncBase
            {
                private readonly Disposable f = new Disposable();

                protected override async ValueTask DisposeAsyncCore()
                {
                    this.f.Dispose();
                    await base.DisposeAsyncCore().ConfigureAwait(false);
                }
            }
            """;

        RoslynAssert.Valid(Analyzer, Disposable, AsyncOnlyCode, AsyncBaseCode, code);
    }

    [Test]
    public static void AsyncOnlyFieldDisposedInOverrideOfDisposeAsyncCoreOfIndirectBase()
    {
        var code = """
            namespace N;

            using System.Threading.Tasks;

            public class Middle<T> : AsyncBase
            {
            }

            public class C : Middle<int>
            {
                private readonly AsyncOnly f = new AsyncOnly();

                protected override async ValueTask DisposeAsyncCore()
                {
                    await this.f.DisposeAsync().ConfigureAwait(false);
                    await base.DisposeAsyncCore().ConfigureAwait(false);
                }
            }
            """;

        RoslynAssert.Valid(Analyzer, AsyncOnlyCode, AsyncBaseCode, code);
    }

    [Test]
    public static void AsyncOnlyFieldDisposedInOverrideOfAbstractDisposeAsyncCore()
    {
        var code = """
            namespace N;

            using System;
            using System.Threading.Tasks;

            public abstract class Base : IAsyncDisposable
            {
                async ValueTask IAsyncDisposable.DisposeAsync()
                {
                    await this.CloseAsync().ConfigureAwait(false);
                    GC.SuppressFinalize(this);
                }

                protected abstract ValueTask DisposeAsyncCore();

                private ValueTask CloseAsync() => this.DisposeAsyncCore();
            }

            public class C : Base
            {
                private readonly AsyncOnly f = new AsyncOnly();

                protected override ValueTask DisposeAsyncCore() => this.f.DisposeAsync();
            }
            """;

        RoslynAssert.Valid(Analyzer, AsyncOnlyCode, code);
    }

    [TestCase("AsyncBase")]
    [TestCase("BothBase")]
    public static void AsyncOnlyTupleDisposedInOverrideOfDisposeAsyncCore(string baseName)
    {
        var code = """
            namespace N;

            using System.Threading.Tasks;

            public class C : AsyncBase
            {
                private readonly (AsyncOnly A, AsyncOnly B) f = (new AsyncOnly(), new AsyncOnly());

                protected override async ValueTask DisposeAsyncCore()
                {
                    await this.f.A.DisposeAsync().ConfigureAwait(false);
                    await this.f.B.DisposeAsync().ConfigureAwait(false);
                    await base.DisposeAsyncCore().ConfigureAwait(false);
                }
            }
            """.AssertReplace("C : AsyncBase", $"C : {baseName}");

        RoslynAssert.Valid(Analyzer, AsyncOnlyCode, baseName == "AsyncBase" ? AsyncBaseCode : BothBaseCode, code);
    }

    // IDISP002 reports it.
    [Test]
    public static void AsyncOnlyFieldNotDisposedInOverrideOfDisposeAsyncCore()
    {
        var code = """
            namespace N;

            using System.Threading.Tasks;

            public class C : AsyncBase
            {
                private readonly AsyncOnly f = new AsyncOnly();

                protected override async ValueTask DisposeAsyncCore()
                {
                    await base.DisposeAsyncCore().ConfigureAwait(false);
                }
            }
            """;

        RoslynAssert.Valid(Analyzer, Descriptor, AsyncOnlyCode, AsyncBaseCode, code);
    }
}
