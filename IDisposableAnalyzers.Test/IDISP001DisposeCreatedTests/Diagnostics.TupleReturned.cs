namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using System.Linq;
using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    internal static class TupleReturned
    {
        private static readonly LocalDeclarationAnalyzer Analyzer = new();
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

        [TestCase("(Disposable, Disposable)", "return (new Disposable(), new Disposable());")]
        [TestCase("(Disposable, int)", "return (new Disposable(), 1);")]
        [TestCase("System.Tuple<Disposable, Disposable>", "return System.Tuple.Create(new Disposable(), new Disposable());")]
        [TestCase("System.Tuple<Disposable, Disposable>", "return new System.Tuple<Disposable, Disposable>(new Disposable(), new Disposable());")]
        [TestCase("(Disposable, Disposable)", "var pair = (new Disposable(), new Disposable()); return pair;")]
        [TestCase("(Disposable, Disposable)", "return Inner();")]
        public static void NeverDisposed(string returnType, string statement)
        {
            var code = """
                namespace N
                {
                                        public static class C
                    {
                        public static void M()
                        {
                            ↓var pair = Create();
                            pair.Item1.M();
                        }

                        private static (Disposable, Disposable) Create()
                        {
                            return (new Disposable(), new Disposable());
                        }

                        private static (Disposable, Disposable) Inner() => (new Disposable(), new Disposable());
                    }
                }
                """.AssertReplace("return (new Disposable(), new Disposable());", statement)
                   .AssertReplace("(Disposable, Disposable) Create()", $"{returnType} Create()");
            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, Disposable, code);
        }

        [TestCase("pair.Item1.Dispose();")]
        [TestCase("pair.Item2.Dispose();")]
        public static void OneElementDisposed(string statement)
        {
            var code = """
                namespace N
                {
                    public static class C
                    {
                        public static void M()
                        {
                            ↓var pair = Create();
                            pair.Item1.Dispose();
                        }

                        private static (Disposable, Disposable) Create() => (new Disposable(), new Disposable());
                    }
                }
                """.AssertReplace("pair.Item1.Dispose();", statement);
            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, Disposable, code);
        }

        [Test]
        public static void NamedElementOneDisposed()
        {
            var code = """
                namespace N
                {
                    public static class C
                    {
                        public static void M()
                        {
                            ↓var pair = Create();
                            pair.First.Dispose();
                        }

                        private static (Disposable First, Disposable Second) Create() => (new Disposable(), new Disposable());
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
                            ↓var pair = Create();
                            pair.Item1.Dispose();

                            static (Disposable, Disposable) Create() => (new Disposable(), new Disposable());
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
                            ↓var pair = this.Pair;
                            pair.Item1.Dispose();
                        }
                    }
                }
                """;
            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, Disposable, code);
        }

        [Test]
        public static void CreatedInOneReturnOnly()
        {
            var code = """
                namespace N
                {
                    public class C
                    {
                        private readonly Disposable cached = new();

                        public void M(bool b)
                        {
                            ↓var pair = this.Create(b);
                            pair.Item1.Dispose();
                        }

                        private (Disposable, Disposable) Create(bool b)
                        {
                            if (b)
                            {
                                return (this.cached, new Disposable());
                            }

                            return (new Disposable(), this.cached);
                        }
                    }
                }
                """;
            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, Disposable, code);
        }

        [TestCase("await CreateAsync()")]
        [TestCase("await CreateAsync().ConfigureAwait(false)")]
        [TestCase("await Task.FromResult((new Disposable(), new Disposable()))")]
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
                            ↓var pair = await CreateAsync();
                            pair.Item1.Dispose();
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

        [TestCase("Factory.Create()")]
        [TestCase("Factory.Open()")]
        [TestCase("Factory.Get()")]
        [TestCase("Factory.Mixed()")]
        public static void MethodWithoutSource(string expression)
        {
            var code = """
                namespace N
                {
                    using BinaryReference;

                    public static class C
                    {
                        public static void M()
                        {
                            ↓var pair = Factory.Create();
                            pair.Item2.ToString();
                        }
                    }
                }
                """.AssertReplace("Factory.Create()", expression);
            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code, settings: Settings.Default.WithMetadataReferences(x => x.Append(TupleFactory.Reference)));
        }

        [TestCase("factory.Create()")]
        [TestCase("factory.Open()")]
        public static void GenericFactoryMethodWithoutSource(string expression)
        {
            var code = """
                namespace N
                {
                    using BinaryReference;

                    public static class C
                    {
                        public static void M(IFactory<(Disposable, int)> factory)
                        {
                            ↓var pair = factory.Create();
                            pair.Item2.ToString();
                        }
                    }
                }
                """.AssertReplace("factory.Create()", expression);
            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code, settings: Settings.Default.WithMetadataReferences(x => x.Append(TupleFactory.Reference)));
        }

        [TestCase("await Factory.CreateAsync()")]
        [TestCase("await Factory.CreateAsync().ConfigureAwait(false)")]
        [TestCase("await Factory.GetValueAsync()")]
        public static void AwaitedMethodWithoutSource(string expression)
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
                            ↓var pair = await Factory.CreateAsync();
                            pair.Item1.Dispose();
                        }
                    }
                }
                """.AssertReplace("await Factory.CreateAsync()", expression);
            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code, settings: Settings.Default.WithMetadataReferences(x => x.Append(TupleFactory.Reference)));
        }
    }
}
