namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class CodeFix
{
    internal static class CollectionExpression
    {
        private static readonly LocalDeclarationAnalyzer Analyzer = new();
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP001DisposeCreated);
        private static readonly AddUsingFix Fix = new();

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

        private const string DisposableBag = """
            namespace N
            {
                using System;
                using System.Collections;
                using System.Collections.Generic;

                public sealed class DisposableBag : IDisposable, IEnumerable<IDisposable>
                {
                    private readonly List<IDisposable> items = new();

                    public void Add(IDisposable item) => this.items.Add(item);

                    public IEnumerator<IDisposable> GetEnumerator() => this.items.GetEnumerator();

                    IEnumerator IEnumerable.GetEnumerator() => this.GetEnumerator();

                    public void Dispose()
                    {
                        foreach (var item in this.items)
                        {
                            item.Dispose();
                        }
                    }
                }
            }
            """;

        [Test]
        public static void DisposableCollectionToUsingDeclaration()
        {
            var before = """
                namespace N
                {
                    public static class C
                    {
                        public static void M()
                        {
                            ↓DisposableBag bag = [new Disposable()];
                        }
                    }
                }
                """;

            var after = """
                namespace N
                {
                    public static class C
                    {
                        public static void M()
                        {
                            using DisposableBag bag = [new Disposable()];
                        }
                    }
                }
                """;
            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, new[] { Disposable, DisposableBag, before }, after, fixTitle: "using");
        }
    }
}
