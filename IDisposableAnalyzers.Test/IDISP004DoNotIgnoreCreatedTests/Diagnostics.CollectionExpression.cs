namespace IDisposableAnalyzers.Test.IDISP004DoNotIgnoreCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    internal static class CollectionExpression
    {
        private static readonly CreationAnalyzer Analyzer = new();
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP004DoNotIgnoreCreated);

        private const string Disposable = """
            namespace N
            {
                using System;

                public sealed class Disposable : IDisposable
                {
                    public void Dispose()
                    {
                    }
                }
            }
            """;

        [TestCase("_ = (IDisposable[])[↓new Disposable()];")]
        [TestCase("_ = (System.Collections.Generic.List<IDisposable>)[↓new Disposable(), .. others];")]
        [TestCase("_ = ((IDisposable[])[↓new Disposable()]);")]
        [TestCase("_ = new IDisposable[] { ↓new Disposable() };")]
        public static void Discarded(string statement)
        {
            var code = """
                namespace N
                {
                    using System;

                    public static class C
                    {
                        public static void M(IDisposable[] others)
                        {
                            _ = (IDisposable[])[↓new Disposable()];
                        }
                    }
                }
                """.AssertReplace("_ = (IDisposable[])[↓new Disposable()];", statement);

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, Disposable, code);
        }

        [TestCase("Count([↓new Disposable()])")]
        [TestCase("Count(new IDisposable[] { ↓new Disposable() })")]
        public static void PassedToMethodThatDoesNotStoreIt(string expression)
        {
            var code = """
                namespace N
                {
                    using System;

                    public static class C
                    {
                        public static int M() => Count([↓new Disposable()]);

                        private static int Count(IDisposable[] items) => items.Length;
                    }
                }
                """.AssertReplace("Count([↓new Disposable()])", expression);

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, Disposable, code);
        }
    }
}
