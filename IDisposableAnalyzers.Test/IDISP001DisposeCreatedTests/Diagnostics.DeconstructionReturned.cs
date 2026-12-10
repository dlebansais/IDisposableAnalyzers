namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using System.Linq;
using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    internal static class DeconstructionReturned
    {
        private static readonly AssignmentAnalyzer Analyzer = new();
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP001DisposeCreated);

        private const string Disposable = """
            namespace N
            {
                using System;

                public class Disposable : IDisposable
                {
                    public void M() { }

                    public void Dispose()
                    {
                    }
                }
            }
            """;

        [TestCase("var (↓a, ↓b) = Create();")]
        [TestCase("(↓var a, ↓var b) = Create();")]
        [TestCase("(↓Disposable a, ↓Disposable b) = Create();")]
        public static void DeclaredLocals(string statement)
        {
            var code = """
                namespace N
                {
                    public static class C
                    {
                        public static void M()
                        {
                            var (a, b) = Create();
                            a.M();
                            b.M();
                        }

                        private static (Disposable, Disposable) Create() => (new Disposable(), new Disposable());
                    }
                }
                """.AssertReplace("var (a, b) = Create();", statement);
            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, Disposable, code);
        }

        [TestCase("var (↓a, ↓b) = Tuple.Create(new Disposable(), new Disposable());")]
        [TestCase("var (↓a, ↓b) = new Tuple<Disposable, Disposable>(new Disposable(), new Disposable());")]
        [TestCase("var (↓a, ↓b) = Create();")]
        public static void DeclaredLocalsFromSystemTuple(string statement)
        {
            var code = """
                namespace N
                {
                    using System;

                    public static class C
                    {
                        public static void M()
                        {
                            var (a, b) = Create();
                            a.M();
                            b.M();
                        }

                        private static Tuple<Disposable, Disposable> Create() => Tuple.Create(new Disposable(), new Disposable());
                    }
                }
                """.AssertReplace("var (a, b) = Create();", statement);
            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, Disposable, code);
        }

        [Test]
        public static void OnlyTheCreatedPosition()
        {
            var code = """
                namespace N
                {
                    public class C
                    {
                        private readonly Disposable cached = new();

                        public void M()
                        {
                            var (↓a, b) = this.Create();
                            a.M();
                            b.M();
                        }

                        private (Disposable, Disposable) Create() => (new Disposable(), this.cached);
                    }
                }
                """;
            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, Disposable, code);
        }

        [Test]
        public static void OnlyTheUndisposedLocal()
        {
            var code = """
                namespace N
                {
                    public static class C
                    {
                        public static void M()
                        {
                            var (a, ↓b) = Create();
                            a.Dispose();
                            b.M();
                        }

                        private static (Disposable, Disposable) Create() => (new Disposable(), new Disposable());
                    }
                }
                """;
            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, Disposable, code);
        }

        [Test]
        public static void LocalFunction()
        {
            var code = """
                namespace N
                {
                    public static class C
                    {
                        public static void M()
                        {
                            var (↓a, n) = Create();
                            a.M();

                            static (Disposable, int) Create() => (new Disposable(), 1);
                        }
                    }
                }
                """;
            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, Disposable, code);
        }

        [Test]
        public static void PropertyGetter()
        {
            var code = """
                namespace N
                {
                    public class C
                    {
                        private (Disposable, Disposable) Pair => (new Disposable(), new Disposable());

                        public void M()
                        {
                            var (a, ↓b) = this.Pair;
                            a.Dispose();
                        }
                    }
                }
                """;
            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, Disposable, code);
        }

        [TestCase("await CreateAsync()")]
        [TestCase("await CreateAsync().ConfigureAwait(false)")]
        public static void Awaited(string expression)
        {
            var code = """
                namespace N
                {
                    using System.Threading.Tasks;

                    public static class C
                    {
                        public static async Task M()
                        {
                            var (↓a, ↓b) = await CreateAsync();
                            a.M();
                        }

                        private static async Task<(Disposable, Disposable)> CreateAsync()
                        {
                            await Task.Delay(1);
                            return (new Disposable(), new Disposable());
                        }
                    }
                }
                """.AssertReplace("await CreateAsync()", expression);
            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, Disposable, code);
        }

        [TestCase("var (↓a, ↓b) = Factory.Create();")]
        [TestCase("var (↓a, n) = Factory.Open();")]
        [TestCase("var (↓a, ↓b) = await Factory.CreateAsync();")]
        public static void MethodWithoutSource(string statement)
        {
            var code = """
                namespace N
                {
                    using System.Threading.Tasks;
                    using BinaryReference;

                    public static class C
                    {
                        public static async Task M()
                        {
                            var (a, b) = Factory.Create();
                            await Task.Delay(1);
                        }
                    }
                }
                """.AssertReplace("var (a, b) = Factory.Create();", statement);
            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code, settings: Settings.Default.WithMetadataReferences(x => x.Append(TupleFactory.Reference)));
        }

        [Test]
        public static void ExistingLocals()
        {
            var code = """
                namespace N
                {
                    public static class C
                    {
                        public static void M()
                        {
                            Disposable a;
                            int n;
                            (↓a, n) = Create();
                            a.M();
                        }

                        private static (Disposable, int) Create() => (new Disposable(), 1);
                    }
                }
                """;
            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, Disposable, code);
        }
    }
}
