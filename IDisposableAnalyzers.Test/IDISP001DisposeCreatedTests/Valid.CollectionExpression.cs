namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid<T>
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

    private const string CompositeCode = """
        namespace N
        {
            using System;

            public sealed class Composite : IDisposable
            {
                private readonly IDisposable[] items;

                public Composite(params IDisposable[] items)
                {
                    this.items = items;
                }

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

    [TestCase("IDisposable[]", "this.items = [d];")]
    [TestCase("IDisposable[]", "this.items = [.. others, d];")]
    [TestCase("IDisposable[]", "this.items = [d, .. others];")]
    [TestCase("IDisposable[]", "IDisposable[] xs = [d]; this.items = xs;")]
    [TestCase("IDisposable[]", "this.items = new IDisposable[] { d };")]
    [TestCase("IDisposable[]", "var xs = new IDisposable[] { d }; this.items = xs;")]
    [TestCase("System.Collections.Generic.List<IDisposable>", "this.items = [d];")]
    [TestCase("System.Collections.Generic.List<IDisposable>", "this.items = new System.Collections.Generic.List<IDisposable> { d };")]
    [TestCase("System.Collections.Immutable.ImmutableArray<IDisposable>", "this.items = [d];")]
    [TestCase("System.Collections.Generic.IReadOnlyList<IDisposable>", "this.items = [d];")]
    public static void LocalStoredInCollectionExpressionField(string fieldType, string statements)
    {
        var code = """
            namespace N
            {
                using System;

                public sealed class C : IDisposable
                {
                    private readonly IDisposable[] items;

                    public C(IDisposable[] others)
                    {
                        var d = new Disposable();
                        this.items = [d];
                    }

                    public void Dispose()
                    {
                        foreach (var item in this.items)
                        {
                            item.Dispose();
                        }
                    }
                }
            }
            """.AssertReplace("IDisposable[] items", $"{fieldType} items")
               .AssertReplace("this.items = [d];", statements);

        RoslynAssert.Valid(Analyzer, Descriptor, Disposable, code);
    }

    [Test]
    public static void UsingDisposableCollectionExpression()
    {
        var code = """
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

        RoslynAssert.Valid(Analyzer, Descriptor, Disposable, DisposableBagCode, code);
    }

    [Test]
    public static void DisposableCollectionExpressionReturned()
    {
        var code = """
            namespace N
            {
                public static class C
                {
                    public static DisposableBag M()
                    {
                        DisposableBag bag = [new Disposable()];
                        return bag;
                    }
                }
            }
            """;

        RoslynAssert.Valid(Analyzer, Descriptor, Disposable, DisposableBagCode, code);
    }

    [Test]
    public static void LocalPassedToParamsWrapper()
    {
        var code = """
            namespace N
            {
                public static class C
                {
                    public static void M()
                    {
                        var d = new Disposable();
                        using var composite = new Composite(d);
                    }
                }
            }
            """;

        RoslynAssert.Valid(Analyzer, Descriptor, Disposable, CompositeCode, code);
    }

    [Test]
    public static void LocalPassedToParamsListWrapper()
    {
        var composite = CompositeCode.AssertReplace("IDisposable[]", "System.Collections.Generic.List<IDisposable>");
        var code = """
            namespace N
            {
                public static class C
                {
                    public static void M()
                    {
                        var d = new Disposable();
                        using var composite = new Composite(d);
                    }
                }
            }
            """;

        RoslynAssert.Valid(Analyzer, Descriptor, Disposable, composite, code);
    }

    [TestCase("using CompositeDisposable disposable = [stream];")]
    [TestCase("using var disposable = new CompositeDisposable { stream };")]
    public static void LocalInUsingCompositeDisposable(string declaration)
    {
        var code = """
            namespace N
            {
                using System.IO;
                using System.Reactive.Disposables;

                public static class C
                {
                    public static void M()
                    {
                        var stream = File.OpenRead(string.Empty);
                        using CompositeDisposable disposable = [stream];
                    }
                }
            }
            """.AssertReplace("using CompositeDisposable disposable = [stream];", declaration);

        RoslynAssert.Valid(Analyzer, Descriptor, code);
    }

    [TestCase("System.Collections.Generic.List<Stream>", "return [first, second];")]
    [TestCase("Stream[]", "return [first, second];")]
    [TestCase("System.Collections.Generic.IReadOnlyList<Stream>", "return [first, second];")]
    [TestCase("System.Collections.Generic.List<Stream>", "return new System.Collections.Generic.List<Stream> { first, second };")]
    [TestCase("Stream[]", "return new[] { first, second };")]
    [TestCase("Stream[]", "return new Stream[] { first, second };")]
    public static void LocalsReturnedInCollection(string returnType, string statement)
    {
        var code = """
            namespace N
            {
                using System.IO;

                public static class C
                {
                    public static Stream[] M(string a, string b)
                    {
                        var first = File.OpenRead(a);
                        var second = File.OpenRead(b);
                        return [first, second];
                    }
                }
            }
            """.AssertReplace("Stream[] M", $"{returnType} M")
               .AssertReplace("return [first, second];", statement);

        RoslynAssert.Valid(Analyzer, Descriptor, code);
    }
}
