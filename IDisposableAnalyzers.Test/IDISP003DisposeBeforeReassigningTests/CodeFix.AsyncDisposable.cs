namespace IDisposableAnalyzers.Test.IDISP003DisposeBeforeReassigningTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class CodeFix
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
        public static void NoFixWhenReassigningField()
        {
            var code = """
                namespace N;

                using System;
                using System.Threading.Tasks;

                public sealed class C : IAsyncDisposable
                {
                    private AsyncOnly f = new AsyncOnly();

                    public void Reset()
                    {
                        ↓this.f = new AsyncOnly();
                    }

                    public ValueTask DisposeAsync() => this.f.DisposeAsync();
                }
                """;

            RoslynAssert.NoFix(Analyzer, Fix, ExpectedDiagnostic, [AsyncOnlyCode, code]);
        }

        [Test]
        public static void NoFixWhenReassigningObjectField()
        {
            var code = """
                namespace N;

                using System;
                using System.Threading.Tasks;

                public sealed class C : IAsyncDisposable
                {
                    private object f = new AsyncOnly();

                    public void Reset()
                    {
                        ↓this.f = new AsyncOnly();
                    }

                    public ValueTask DisposeAsync() => ((IAsyncDisposable)this.f).DisposeAsync();
                }
                """;

            RoslynAssert.NoFix(Analyzer, Fix, ExpectedDiagnostic, [AsyncOnlyCode, code]);
        }

        [Test]
        public static void ReassigningFieldInTestFixtureDisposedInTearDown()
        {
            var before = """
                namespace N;

                using NUnit.Framework;

                public class Tests
                {
                    private AsyncOnly? f;

                    [SetUp]
                    public void SetUp()
                    {
                        ↓this.f = new AsyncOnly();
                    }
                }
                """;

            var after = """
                namespace N;

                using System.Threading.Tasks;
                using NUnit.Framework;

                public class Tests
                {
                    private AsyncOnly? f;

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
                            await this.f.DisposeAsync().ConfigureAwait(false);
                        }
                    }
                }
                """;

            RoslynAssert.NoFix(Analyzer, Fix, ExpectedDiagnostic, [AsyncOnlyCode, before]);
            RoslynAssert.CodeFix(Analyzer, new DisposeInTearDownFix(), ExpectedDiagnostic, [AsyncOnlyCode, before], after);
        }
    }
}
