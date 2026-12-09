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
        public static void NoFixWhenReassigningFieldInTestFixture()
        {
            var code = """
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

            RoslynAssert.NoFix(Analyzer, Fix, ExpectedDiagnostic, [AsyncOnlyCode, code]);
            RoslynAssert.NoFix(Analyzer, new DisposeInTearDownFix(), ExpectedDiagnostic, [AsyncOnlyCode, code]);
        }
    }
}
