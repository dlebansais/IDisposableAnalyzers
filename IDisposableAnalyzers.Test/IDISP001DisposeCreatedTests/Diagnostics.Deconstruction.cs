namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    internal static class Deconstruction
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

        [TestCase("var (↓a, ↓b) = (new Disposable(), new Disposable());")]
        [TestCase("(↓var a, ↓var b) = (new Disposable(), new Disposable());")]
        [TestCase("(↓Disposable a, ↓Disposable b) = (new Disposable(), new Disposable());")]
        [TestCase("var (n, (↓a, ↓b)) = (1, (new Disposable(), new Disposable()));")]
        [TestCase("(int n, (↓var a, ↓var b)) = (1, (new Disposable(), new Disposable()));")]
        public static void DeclaredLocals(string statement)
        {
            var code = """
                namespace N
                {
                    public static class C
                    {
                        public static void M()
                        {
                            var (a, b) = (new Disposable(), new Disposable());
                            a.M();
                            b.M();
                        }
                    }
                }
                """.AssertReplace("var (a, b) = (new Disposable(), new Disposable());", statement);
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
                            var (a, ↓b) = (new Disposable(), new Disposable());
                            a.M();
                            b.M();
                            a.Dispose();
                        }
                    }
                }
                """;
            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, Disposable, code);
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
                            (↓a, n) = (new Disposable(), 1);
                            a.M();
                        }
                    }
                }
                """;
            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, Disposable, code);
        }
    }
}
