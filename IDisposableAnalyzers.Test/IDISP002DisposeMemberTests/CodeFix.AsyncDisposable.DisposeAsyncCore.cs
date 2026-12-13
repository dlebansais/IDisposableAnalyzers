namespace IDisposableAnalyzers.Test.IDISP002DisposeMemberTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class CodeFix
{
    internal static partial class AsyncDisposable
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
        public static void FieldInOverrideOfDisposeAsyncCore()
        {
            var before = """
                namespace N;

                using System.Threading.Tasks;

                public class C : AsyncBase
                {
                    ↓private readonly AsyncOnly f = new AsyncOnly();

                    protected override async ValueTask DisposeAsyncCore()
                    {
                        await base.DisposeAsyncCore().ConfigureAwait(false);
                    }
                }
                """;

            var after = """
                namespace N;

                using System.Threading.Tasks;

                public class C : AsyncBase
                {
                    private readonly AsyncOnly f = new AsyncOnly();

                    protected override async ValueTask DisposeAsyncCore()
                    {
                        await base.DisposeAsyncCore().ConfigureAwait(false);
                        await this.f.DisposeAsync().ConfigureAwait(false);
                    }
                }
                """;

            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, [AsyncOnlyCode, AsyncBaseCode, before], after);
        }

        [Test]
        public static void FieldInExpressionBodyOverrideOfDisposeAsyncCore()
        {
            var before = """
                namespace N;

                using System.Threading.Tasks;

                public class C : AsyncBase
                {
                    ↓private readonly AsyncOnly f = new AsyncOnly();

                    protected override ValueTask DisposeAsyncCore() => base.DisposeAsyncCore();
                }
                """;

            var after = """
                namespace N;

                using System.Threading.Tasks;

                public class C : AsyncBase
                {
                    private readonly AsyncOnly f = new AsyncOnly();

                    protected override async ValueTask DisposeAsyncCore()
                    {
                        await base.DisposeAsyncCore().ConfigureAwait(false);
                        await this.f.DisposeAsync().ConfigureAwait(false);
                    }
                }
                """;

            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, [AsyncOnlyCode, AsyncBaseCode, before], after);
        }

        [Test]
        public static void FieldInOverrideOfDisposeAsyncCoreWhenDisposeIsOverriddenToo()
        {
            var before = """
                namespace N;

                using System.Threading.Tasks;

                public class C : BothBase
                {
                    ↓private readonly AsyncOnly f = new AsyncOnly();

                    protected override void Dispose(bool disposing)
                    {
                        base.Dispose(disposing);
                    }

                    protected override async ValueTask DisposeAsyncCore()
                    {
                        await base.DisposeAsyncCore().ConfigureAwait(false);
                    }
                }
                """;

            var after = """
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
                        await base.DisposeAsyncCore().ConfigureAwait(false);
                        await this.f.DisposeAsync().ConfigureAwait(false);
                    }
                }
                """;

            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, [AsyncOnlyCode, BothBaseCode, before], after);
        }

        [Test]
        public static void SyncOnlyFieldInOverrideOfDisposeAsyncCore()
        {
            var before = """
                namespace N;

                using System.Threading.Tasks;

                public class C : AsyncBase
                {
                    ↓private readonly SyncOnly f = new SyncOnly();

                    protected override async ValueTask DisposeAsyncCore()
                    {
                        await base.DisposeAsyncCore().ConfigureAwait(false);
                    }
                }
                """;

            var after = """
                namespace N;

                using System.Threading.Tasks;

                public class C : AsyncBase
                {
                    private readonly SyncOnly f = new SyncOnly();

                    protected override async ValueTask DisposeAsyncCore()
                    {
                        await base.DisposeAsyncCore().ConfigureAwait(false);
                        this.f.Dispose();
                    }
                }
                """;

            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, [AsyncOnlyCode, AsyncBaseCode, before], after);
        }
    }
}
