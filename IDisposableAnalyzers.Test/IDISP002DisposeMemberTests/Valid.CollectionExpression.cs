namespace IDisposableAnalyzers.Test.IDISP002DisposeMemberTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid
{
    private const string DisposableBagCode = """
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

    [TestCase("private readonly IDisposable[] items = [new Disposable()];")]
    [TestCase("private readonly System.Collections.Generic.List<IDisposable> items = [new Disposable(), new Disposable()];")]
    public static void CollectionExpressionOfCreatedField(string declaration)
    {
        var code = """
            namespace N
            {
                using System;

                public sealed class C : IDisposable
                {
                    private readonly IDisposable[] items = [new Disposable()];

                    public void Dispose()
                    {
                        foreach (var item in this.items)
                        {
                            item.Dispose();
                        }
                    }
                }
            }
            """.AssertReplace("private readonly IDisposable[] items = [new Disposable()];", declaration);

        RoslynAssert.Valid(Analyzer, DisposableCode, code);
    }

    [TestCase("this.bag.Dispose();")]
    [TestCase("this.bag?.Dispose();")]
    public static void DisposableCollectionExpressionFieldDisposed(string dispose)
    {
        var code = """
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
            """.AssertReplace("this.bag.Dispose();", dispose);

        RoslynAssert.Valid(Analyzer, DisposableCode, DisposableBagCode, code);
    }
}
