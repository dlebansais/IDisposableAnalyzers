namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    internal static class Tuple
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

        [TestCase("(new Disposable(), new Disposable())")]
        [TestCase("(new Disposable(), 1)")]
        [TestCase("((new Disposable(), new Disposable()))")]
        [TestCase("System.Tuple.Create(new Disposable(), new Disposable())")]
        [TestCase("new System.Tuple<Disposable, Disposable>(new Disposable(), new Disposable())")]
        public static void NeverDisposed(string expression)
        {
            var code = """
                namespace N
                {
                    public static class C
                    {
                        public static void M()
                        {
                            ↓var pair = (new Disposable(), new Disposable());
                            pair.Item1.M();
                        }
                    }
                }
                """.AssertReplace("(new Disposable(), new Disposable())", expression);
            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, Disposable, code);
        }

        [TestCase("(new Disposable(), new Disposable())", "pair.Item1.Dispose();")]
        [TestCase("(new Disposable(), new Disposable())", "pair.Item2.Dispose();")]
        [TestCase("System.Tuple.Create(new Disposable(), new Disposable())", "pair.Item1.Dispose();")]
        [TestCase("new System.Tuple<Disposable, Disposable>(new Disposable(), new Disposable())", "pair.Item2.Dispose();")]
        public static void OneElementDisposed(string expression, string statement)
        {
            var code = """
                namespace N
                {
                    public static class C
                    {
                        public static void M()
                        {
                            ↓var pair = (new Disposable(), new Disposable());
                            pair.Item1.Dispose();
                        }
                    }
                }
                """.AssertReplace("(new Disposable(), new Disposable())", expression)
                   .AssertReplace("pair.Item1.Dispose();", statement);
            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, Disposable, code);
        }

        [TestCase("↓var pair = (First: new Disposable(), Second: new Disposable());")]
        [TestCase("↓(Disposable First, Disposable Second) pair = (new Disposable(), new Disposable());")]
        public static void NamedElementOneDisposed(string declaration)
        {
            var code = """
                namespace N
                {
                    public static class C
                    {
                        public static void M()
                        {
                            ↓var pair = (First: new Disposable(), Second: new Disposable());
                            pair.First.Dispose();
                            pair.Item1.M();
                            pair.Second.M();
                        }
                    }
                }
                """.AssertReplace("↓var pair = (First: new Disposable(), Second: new Disposable());", declaration);
            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, Disposable, code);
        }

        [Test]
        public static void DisposedOnOneBranchOnly()
        {
            var code = """
                namespace N
                {
                    public static class C
                    {
                        public static void M(bool condition)
                        {
                            ↓var pair = (new Disposable(), new Disposable());
                            if (condition)
                            {
                                pair.Item1.Dispose();
                            }

                            pair.Item2.Dispose();
                        }
                    }
                }
                """;
            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, Disposable, code);
        }

        [Test]
        public static void WholeTupleUsedWithoutHandOff()
        {
            var code = """
                namespace N
                {
                    public static class C
                    {
                        public static string M()
                        {
                            ↓var pair = (new Disposable(), new Disposable());
                            pair.Item1.Dispose();
                            return pair.ToString();
                        }
                    }
                }
                """;
            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, Disposable, code);
        }
    }
}
