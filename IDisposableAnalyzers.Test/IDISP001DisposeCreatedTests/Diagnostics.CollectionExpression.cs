namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    internal static class CollectionExpression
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

        private const string BuiltBag = """
            namespace N
            {
                using System;
                using System.Collections;
                using System.Collections.Generic;
                using System.Runtime.CompilerServices;

                [CollectionBuilder(typeof(BuiltBag), nameof(BuiltBag.Create))]
                public sealed class BuiltBag : IDisposable, IEnumerable<IDisposable>
                {
                    private readonly IDisposable[] items;

                    private BuiltBag(IDisposable[] items)
                    {
                        this.items = items;
                    }

                    public static BuiltBag Create(ReadOnlySpan<IDisposable> items) => new BuiltBag(items.ToArray());

                    public IEnumerator<IDisposable> GetEnumerator() => ((IEnumerable<IDisposable>)this.items).GetEnumerator();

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

        [TestCase("DisposableBag bag = [new Disposable()];")]
        [TestCase("DisposableBag bag = [];")]
        [TestCase("var bag = new DisposableBag { new Disposable() };")]
        public static void DisposableCollectionNotDisposed(string declaration)
        {
            var code = """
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
                """.AssertReplace("DisposableBag bag = [new Disposable()];", declaration);

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, Disposable, DisposableBag, code);
        }

        [TestCase("BuiltBag bag = [new Disposable()];")]
        [TestCase("var bag = BuiltBag.Create(new System.IDisposable[] { new Disposable() });")]
        public static void CollectionBuilderNotDisposed(string declaration)
        {
            var code = """
                namespace N
                {
                    public static class C
                    {
                        public static void M()
                        {
                            ↓BuiltBag bag = [new Disposable()];
                        }
                    }
                }
                """.AssertReplace("BuiltBag bag = [new Disposable()];", declaration);

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, Disposable, BuiltBag, code);
        }

        [TestCase("IDisposable[] xs = [d];")]
        [TestCase("var xs = new IDisposable[] { d };")]
        public static void LocalInCollectionExpressionNotStored(string declaration)
        {
            var code = """
                namespace N
                {
                    using System;

                    public static class C
                    {
                        public static int M()
                        {
                            ↓var d = new Disposable();
                            IDisposable[] xs = [d];
                            return xs.Length;
                        }
                    }
                }
                """.AssertReplace("IDisposable[] xs = [d];", declaration);

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, Disposable, code);
        }

        [TestCase("return [.. queue];")]
        [TestCase("List<int> xs = [.. queue]; return xs;")]
        public static void SpreadOfDisposableCollectionIsNotReturningIt(string statement)
        {
            var code = """
                namespace N
                {
                    using System.Collections.Concurrent;
                    using System.Collections.Generic;

                    public static class C
                    {
                        public static List<int> M()
                        {
                            ↓var queue = new BlockingCollection<int>();
                            queue.Add(1);
                            return [.. queue];
                        }
                    }
                }
                """.AssertReplace("return [.. queue];", statement);

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }
    }
}
