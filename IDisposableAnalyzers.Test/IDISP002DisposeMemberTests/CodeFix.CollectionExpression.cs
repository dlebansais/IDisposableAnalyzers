namespace IDisposableAnalyzers.Test.IDISP002DisposeMemberTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class CodeFix
{
    internal static class CollectionExpression
    {
        private static readonly FieldAndPropertyDeclarationAnalyzer Analyzer = new();
        private static readonly DisposeMemberFix Fix = new();
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP002DisposeMember);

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

        [TestCase("[new Disposable()]")]
        [TestCase("[]")]
        [TestCase("new DisposableBag { new Disposable() }")]
        public static void FieldInitializer(string expression)
        {
            var before = """
                namespace N
                {
                    using System;

                    public sealed class C : IDisposable
                    {
                        ↓private readonly DisposableBag bag = [new Disposable()];

                        public void Dispose()
                        {
                        }
                    }
                }
                """.AssertReplace("[new Disposable()]", expression);

            var after = """
                namespace N
                {
                    using System;

                    public sealed class C : IDisposable
                    {
                        private readonly DisposableBag bag = [new Disposable()];

                        public void Dispose()
                        {
                            this.bag.Dispose();
                        }
                    }
                }
                """.AssertReplace("[new Disposable()]", expression);
            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, new[] { Disposable, DisposableBag, before }, after);
        }

        [Test]
        public static void PropertyInitializer()
        {
            var before = """
                namespace N
                {
                    using System;

                    public sealed class C : IDisposable
                    {
                        ↓public DisposableBag Bag { get; } = [new Disposable()];

                        public void Dispose()
                        {
                        }
                    }
                }
                """;

            var after = """
                namespace N
                {
                    using System;

                    public sealed class C : IDisposable
                    {
                        public DisposableBag Bag { get; } = [new Disposable()];

                        public void Dispose()
                        {
                            this.Bag.Dispose();
                        }
                    }
                }
                """;
            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, new[] { Disposable, DisposableBag, before }, after);
        }

        [Test]
        public static void FieldAssignedInConstructor()
        {
            var before = """
                namespace N
                {
                    using System;

                    public sealed class C : IDisposable
                    {
                        ↓private readonly DisposableBag bag;

                        public C()
                        {
                            this.bag = [new Disposable()];
                        }

                        public void Dispose()
                        {
                        }
                    }
                }
                """;

            var after = """
                namespace N
                {
                    using System;

                    public sealed class C : IDisposable
                    {
                        private readonly DisposableBag bag;

                        public C()
                        {
                            this.bag = [new Disposable()];
                        }

                        public void Dispose()
                        {
                            this.bag.Dispose();
                        }
                    }
                }
                """;
            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, new[] { Disposable, DisposableBag, before }, after);
        }
    }
}
