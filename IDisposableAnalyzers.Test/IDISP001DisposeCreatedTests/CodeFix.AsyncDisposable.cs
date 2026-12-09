namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class CodeFix
{
    internal static class AsyncDisposable
    {
        private static readonly LocalDeclarationAnalyzer Analyzer = new();
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP001DisposeCreated);
        private static readonly AddUsingFix Fix = new();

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

        [Test]
        public static void AwaitUsingDeclaration()
        {
            var before = """
                namespace N;

                using System.Threading.Tasks;

                public static class C
                {
                    public static async Task M()
                    {
                        ↓var x = new AsyncOnly();
                        await Task.Yield();
                    }
                }
                """;

            var after = """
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
                """;

            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, [AsyncOnlyCode, before], after, fixTitle: "using");
        }

        [Test]
        public static void AwaitUsingToEndOfBlock()
        {
            var before = """
                namespace N;

                using System.Threading.Tasks;

                public static class C
                {
                    public static async Task M()
                    {
                        ↓var x = new AsyncOnly();
                        await Task.Yield();
                    }
                }
                """;

            var after = """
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

            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, [AsyncOnlyCode, before], after, fixTitle: "Add using to end of block.");
        }

        [Test]
        public static void AwaitUsingInAsyncLambda()
        {
            var before = """
                namespace N;

                using System;
                using System.Threading.Tasks;

                public static class C
                {
                    public static Func<Task> M() => async () =>
                    {
                        ↓var x = new AsyncOnly();
                        await Task.Yield();
                    };
                }
                """;

            var after = """
                namespace N;

                using System;
                using System.Threading.Tasks;

                public static class C
                {
                    public static Func<Task> M() => async () =>
                    {
                        await using var x = new AsyncOnly();
                        await Task.Yield();
                    };
                }
                """;

            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, [AsyncOnlyCode, before], after, fixTitle: "using");
        }

        [Test]
        public static void AwaitUsingInAsyncLocalFunction()
        {
            var before = """
                namespace N;

                using System.Threading.Tasks;

                public static class C
                {
                    public static Task M()
                    {
                        return Local();

                        static async Task Local()
                        {
                            ↓var x = new AsyncOnly();
                            await Task.Yield();
                        }
                    }
                }
                """;

            var after = """
                namespace N;

                using System.Threading.Tasks;

                public static class C
                {
                    public static Task M()
                    {
                        return Local();

                        static async Task Local()
                        {
                            await using var x = new AsyncOnly();
                            await Task.Yield();
                        }
                    }
                }
                """;

            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, [AsyncOnlyCode, before], after, fixTitle: "using");
        }

        [Test]
        public static void UsingForTypeImplementingBoth()
        {
            var before = """
                namespace N;

                using System.Threading.Tasks;

                public static class C
                {
                    public static async Task M()
                    {
                        ↓var x = new Both();
                        await Task.Yield();
                    }
                }
                """;

            var after = """
                namespace N;

                using System.Threading.Tasks;

                public static class C
                {
                    public static async Task M()
                    {
                        using var x = new Both();
                        await Task.Yield();
                    }
                }
                """;

            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, [AsyncOnlyCode, before], after, fixTitle: "using");
        }

        [Test]
        public static void NoFixInSyncMethod()
        {
            var code = """
                namespace N;

                public static class C
                {
                    public static void M()
                    {
                        ↓var x = new AsyncOnly();
                    }
                }
                """;

            RoslynAssert.NoFix(Analyzer, Fix, ExpectedDiagnostic, [AsyncOnlyCode, code]);
        }

        [Test]
        public static void NoFixInLambdaThatIsNotAsync()
        {
            var code = """
                namespace N;

                using System;

                public static class C
                {
                    public static Action M() => () =>
                    {
                        ↓var x = new AsyncOnly();
                    };
                }
                """;

            RoslynAssert.NoFix(Analyzer, Fix, ExpectedDiagnostic, [AsyncOnlyCode, code]);
        }
    }
}
