namespace IDisposableAnalyzers.Test.IDISP002DisposeMemberTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class CodeFix
{
    internal static class AsyncDisposable
    {
        private static readonly FieldAndPropertyDeclarationAnalyzer Analyzer = new();
        private static readonly DisposeMemberFix Fix = new();
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP002DisposeMember);

        private const string AsyncOnlyCode = """
            namespace N;

            using System;
            using System.Threading.Tasks;

            public sealed class AsyncOnly : IAsyncDisposable
            {
                public ValueTask DisposeAsync() => ValueTask.CompletedTask;
            }

            public sealed class SyncOnly : IDisposable
            {
                public void Dispose()
                {
                }
            }
            """;

        [Test]
        public static void FieldInAsyncDisposableClass()
        {
            var before = """
                namespace N;

                using System;
                using System.Threading.Tasks;

                public sealed class C : IAsyncDisposable
                {
                    ↓private readonly AsyncOnly f = new AsyncOnly();

                    public async ValueTask DisposeAsync()
                    {
                        await Task.Yield();
                    }
                }
                """;

            var after = """
                namespace N;

                using System;
                using System.Threading.Tasks;

                public sealed class C : IAsyncDisposable
                {
                    private readonly AsyncOnly f = new AsyncOnly();

                    public async ValueTask DisposeAsync()
                    {
                        await Task.Yield();
                        await this.f.DisposeAsync().ConfigureAwait(false);
                    }
                }
                """;

            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, [AsyncOnlyCode, before], after);
        }

        [Test]
        public static void FieldInClassImplementingBoth()
        {
            var before = """
                namespace N;

                using System;
                using System.Threading.Tasks;

                public sealed class C : IDisposable, IAsyncDisposable
                {
                    ↓private readonly AsyncOnly f = new AsyncOnly();

                    public void Dispose()
                    {
                    }

                    public async ValueTask DisposeAsync()
                    {
                        await Task.Yield();
                    }
                }
                """;

            var after = """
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
                        await Task.Yield();
                        await this.f.DisposeAsync().ConfigureAwait(false);
                    }
                }
                """;

            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, [AsyncOnlyCode, before], after);
        }

        [Test]
        public static void SyncFieldInClassImplementingBothDisposedInDisposeAsyncOnly()
        {
            var code = """
                namespace N;

                using System;
                using System.Threading.Tasks;

                public sealed class C : IDisposable, IAsyncDisposable
                {
                    ↓private readonly SyncOnly f = new SyncOnly();

                    public void Dispose()
                    {
                    }

                    public async ValueTask DisposeAsync()
                    {
                        await Task.Yield();
                        this.f.Dispose();
                    }
                }
                """;

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, AsyncOnlyCode, code);
        }

        [Test]
        public static void NoFixForFieldInDisposableClass()
        {
            var code = """
                namespace N;

                using System;

                public sealed class C : IDisposable
                {
                    ↓private readonly AsyncOnly f = new AsyncOnly();

                    public void Dispose()
                    {
                    }
                }
                """;

            RoslynAssert.NoFix(Analyzer, Fix, ExpectedDiagnostic, [AsyncOnlyCode, code]);
        }

        [Test]
        public static void NoFixForFieldInDisposableClassWithVirtualDispose()
        {
            var code = """
                namespace N;

                using System;

                public class C : IDisposable
                {
                    ↓private readonly AsyncOnly f = new AsyncOnly();

                    public void Dispose()
                    {
                        this.Dispose(true);
                        GC.SuppressFinalize(this);
                    }

                    protected virtual void Dispose(bool disposing)
                    {
                    }
                }
                """;

            RoslynAssert.NoFix(Analyzer, Fix, ExpectedDiagnostic, [AsyncOnlyCode, code]);
        }

        [Test]
        public static void NoFixForFieldInTestFixture()
        {
            var code = """
                namespace N;

                using NUnit.Framework;

                public class Tests
                {
                    ↓private AsyncOnly? f;

                    [SetUp]
                    public void SetUp()
                    {
                        this.f = new AsyncOnly();
                    }

                    [TearDown]
                    public void TearDown()
                    {
                    }
                }
                """;

            RoslynAssert.NoFix(Analyzer, Fix, ExpectedDiagnostic, [AsyncOnlyCode, code]);
            RoslynAssert.NoFix(Analyzer, new DisposeInTearDownFix(), ExpectedDiagnostic, [AsyncOnlyCode, code]);
        }
    }
}
