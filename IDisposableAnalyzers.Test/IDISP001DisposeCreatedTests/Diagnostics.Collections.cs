namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    internal static class Collections
    {
        private static readonly LocalDeclarationAnalyzer Analyzer = new();
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP001DisposeCreated);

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

        [TestCase("new Composite(new System.IDisposable[] { d })")]
        [TestCase("new Composite([d])")]
        [TestCase("new Composite(d)")]
        public static void LocalPassedToWrapperThatDoesNotDisposeTheCollection(string creation)
        {
            var composite = """
                namespace N
                {
                    using System;
                    using System.Linq;

                    public sealed class Composite : IDisposable
                    {
                        private readonly IDisposable[] items;

                        public Composite(params IDisposable[] items)
                        {
                            this.items = items.ToArray();
                        }

                        public int Count => this.items.Length;

                        public void Dispose()
                        {
                        }
                    }
                }
                """;

            var code = """
                namespace N
                {
                    public static class C
                    {
                        public static void M()
                        {
                            ↓var d = new Disposable();
                            using var composite = new Composite(d);
                        }
                    }
                }
                """.AssertReplace("new Composite(d)", creation);

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, Disposable, composite, code);
        }

        [Test]
        public static void LocalPassedToImmutableCollectionThatIsDiscarded()
        {
            var code = """
                namespace N
                {
                    using System;
                    using System.Collections.Immutable;

                    public static class C
                    {
                        public static void M()
                        {
                            ↓var d = new Disposable();
                            _ = ImmutableArray.Create<IDisposable>(d);
                        }
                    }
                }
                """;

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, Disposable, code);
        }
    }
}
