namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    internal static class TupleElementAssigned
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

        [TestCase("(Disposable?, int) pair = (null, 1);", "pair.Item1 = new Disposable();")]
        [TestCase("(Disposable?, int) pair = default;", "pair.Item1 = new Disposable();")]
        [TestCase("(Disposable? First, int Second) pair = (null, 1);", "pair.First = new Disposable();")]
        public static void CreationAssignedToElementNotDisposed(string declaration, string assignment)
        {
            var code = """
                namespace N
                {
                    public static class C
                    {
                        public static void M()
                        {
                            ↓(Disposable?, int) pair = (null, 1);
                            pair.Item1 = new Disposable();
                        }
                    }
                }
                """.AssertReplace("(Disposable?, int) pair = (null, 1);", declaration)
                   .AssertReplace("pair.Item1 = new Disposable();", assignment);
            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, Disposable, code);
        }

        [Test]
        public static void CreationAssignedToOtherElementNotDisposed()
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
                            pair.Item2 = new Disposable();
                        }
                    }
                }
                """;
            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, Disposable, code);
        }
    }
}
