namespace IDisposableAnalyzers.Test.IDISP004DoNotIgnoreCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    internal static class Collections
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

        [TestCase("items.ToArray()")]
        [TestCase("items")]
        public static void CreatedPassedToWrapperThatCopiesTheCollectionWithoutDisposingIt(string value)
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

                        public int Count => this.items.Count();

                        public void Dispose()
                        {
                        }
                    }
                }
                """.AssertReplace("items.ToArray()", value);

            var code = """
                namespace N
                {
                    public static class C
                    {
                        public static void M()
                        {
                            using var composite = new Composite(↓new Disposable());
                        }
                    }
                }
                """;

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, Disposable, composite, code);
        }

        [Test]
        public static void CreatedPassedToImmutableCollectionThatIsDiscarded()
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
                            _ = ImmutableArray.Create<IDisposable>(↓new Disposable());
                        }
                    }
                }
                """;

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, Disposable, code);
        }
    }
}
