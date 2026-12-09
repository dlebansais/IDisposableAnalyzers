namespace IDisposableAnalyzers.Test.IDISP002DisposeMemberTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class CodeFix
{
    internal static partial class AsyncDisposable
    {
        [Test]
        public static void ObjectFieldInAsyncDisposableClass()
        {
            var before = """
                namespace N;

                using System;
                using System.Threading.Tasks;

                public sealed class C : IAsyncDisposable
                {
                    ↓private readonly object f = new AsyncOnly();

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
                    private readonly object f = new AsyncOnly();

                    public async ValueTask DisposeAsync()
                    {
                        await Task.Yield();
                        await ((IAsyncDisposable)this.f).DisposeAsync().ConfigureAwait(false);
                    }
                }
                """;

            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, [AsyncOnlyCode, before], after);
        }

        [Test]
        public static void ObjectFieldInClassImplementingBothDisposedInDisposeAsyncOnly()
        {
            var code = """
                namespace N;

                using System;
                using System.Threading.Tasks;

                public sealed class C : IDisposable, IAsyncDisposable
                {
                    private readonly object f = new AsyncOnly();

                    public void Dispose()
                    {
                    }

                    public async ValueTask DisposeAsync()
                    {
                        await ((IAsyncDisposable)this.f).DisposeAsync().ConfigureAwait(false);
                    }
                }
                """;

            RoslynAssert.Valid(Analyzer, AsyncOnlyCode, code);
        }

        [Test]
        public static void ObjectFieldInTestFixture()
        {
            var before = """
                namespace N;

                using NUnit.Framework;

                public class Tests
                {
                    ↓private object? f;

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

            var after = """
                namespace N;

                using System.Threading.Tasks;
                using NUnit.Framework;

                public class Tests
                {
                    private object? f;

                    [SetUp]
                    public void SetUp()
                    {
                        this.f = new AsyncOnly();
                    }

                    [TearDown]
                    public async Task TearDown()
                    {
                        if (this.f is not null)
                        {
                            await ((System.IAsyncDisposable)this.f).DisposeAsync().ConfigureAwait(false);
                        }
                    }
                }
                """;

            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, [AsyncOnlyCode, before], after);
            RoslynAssert.CodeFix(Analyzer, TearDownFix, ExpectedDiagnostic, [AsyncOnlyCode, before], after);
        }
    }
}
