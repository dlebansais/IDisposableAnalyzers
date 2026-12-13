namespace IDisposableAnalyzers.Test.IDISP002DisposeMemberTests;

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
    public static void AsyncOnlyFieldDisposedInOverrideOfDisposeAsyncCoreWhenDisposeIsOverriddenToo()
    {
        var code = """
            namespace N;

            using System.Threading.Tasks;

            public class C : BothBase
            {
                private readonly AsyncOnly f = new AsyncOnly();

                protected override void Dispose(bool disposing)
                {
                    base.Dispose(disposing);
                }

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
    public static void DisposableFieldDisposedInOverrideOfDisposeOnly()
    {
        var code = """
            namespace N;

            using System.IO;
            using System.Threading.Tasks;

            public class C : BothBase
            {
                private readonly FileStream f = File.OpenRead("file.txt");

                protected override void Dispose(bool disposing)
                {
                    if (disposing)
                    {
                        this.f.Dispose();
                    }

                    base.Dispose(disposing);
                }

                protected override async ValueTask DisposeAsyncCore()
                {
                    await base.DisposeAsyncCore().ConfigureAwait(false);
                }
            }
            """;

        RoslynAssert.Valid(Analyzer, AsyncOnlyCode, BothBaseCode, code);
    }

    [Test]
    public static void MixedTupleDisposedInOverridesOfDisposeAndDisposeAsyncCore()
    {
        var code = """
            namespace N;

            using System.IO;
            using System.Threading.Tasks;

            public class C : BothBase
            {
                private readonly (AsyncOnly A, FileStream B) f = (new AsyncOnly(), File.OpenRead("file.txt"));

                protected override void Dispose(bool disposing)
                {
                    if (disposing)
                    {
                        this.f.B.Dispose();
                    }

                    base.Dispose(disposing);
                }

                protected override async ValueTask DisposeAsyncCore()
                {
                    await this.f.A.DisposeAsync().ConfigureAwait(false);
                    await base.DisposeAsyncCore().ConfigureAwait(false);
                }
            }
            """;

        RoslynAssert.Valid(Analyzer, AsyncOnlyCode, BothBaseCode, code);
    }

    [Test]
    public static void AsyncOnlyFieldDisposedInOverrideOfDisposeAsyncCoreWhenDisposeAsyncIsOverriddenToo()
    {
        var code = """
            namespace N;

            using System;
            using System.Threading.Tasks;

            public class Base : IAsyncDisposable
            {
                public virtual async ValueTask DisposeAsync()
                {
                    await this.DisposeAsyncCore().ConfigureAwait(false);
                    GC.SuppressFinalize(this);
                }

                protected virtual ValueTask DisposeAsyncCore() => default;
            }

            public class C : Base
            {
                private readonly AsyncOnly f = new AsyncOnly();

                public override async ValueTask DisposeAsync()
                {
                    await base.DisposeAsync().ConfigureAwait(false);
                }

                protected override async ValueTask DisposeAsyncCore() => await this.f.DisposeAsync().ConfigureAwait(false);
            }
            """;

        RoslynAssert.Valid(Analyzer, AsyncOnlyCode, code);
    }

    [Test]
    public static void FieldAssignedInOneTimeSetUpDisposedInOverrideOfDisposeAsyncCore()
    {
        var code = """
            namespace N;

            using System.Threading.Tasks;
            using NUnit.Framework;

            public class C : AsyncBase
            {
                private AsyncOnly? f;

                [OneTimeSetUp]
                public void OneTimeSetUp()
                {
                    this.f = new AsyncOnly();
                }

                protected override async ValueTask DisposeAsyncCore()
                {
                    if (this.f is not null)
                    {
                        await this.f.DisposeAsync().ConfigureAwait(false);
                    }

                    await base.DisposeAsyncCore().ConfigureAwait(false);
                }
            }
            """;

        RoslynAssert.Valid(Analyzer, AsyncOnlyCode, AsyncBaseCode, code);
    }

    [Test]
    public static void AsyncOnlyFieldDisposedInOverrideOfDisposeOnly()
    {
        var code = """
            namespace N;

            using System.Threading.Tasks;

            public class C : BothBase
            {
                private readonly AsyncOnly f = new AsyncOnly();

                protected override void Dispose(bool disposing)
                {
                    if (disposing)
                    {
                        this.f.DisposeAsync().AsTask().GetAwaiter().GetResult();
                    }

                    base.Dispose(disposing);
                }

                protected override ValueTask DisposeAsyncCore() => base.DisposeAsyncCore();
            }
            """;

        RoslynAssert.Valid(Analyzer, AsyncOnlyCode, BothBaseCode, code);
    }
}
