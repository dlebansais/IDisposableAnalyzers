namespace IDisposableAnalyzers.Test.IDISP004DoNotIgnoreCreatedTests;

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

    [TestCase("List<IDisposable> xs = [new Disposable(), System.IO.File.OpenRead(string.Empty)];")]
    [TestCase("IDisposable[] xs = [new Disposable(), .. others];")]
    [TestCase("IDisposable[] xs = [.. others, new Disposable()];")]
    [TestCase("var xs = new List<IDisposable> { new Disposable(), System.IO.File.OpenRead(string.Empty) };")]
    public static void CollectionExpressionReturned(string declaration)
    {
        var code = """
            namespace N
            {
                using System;
                using System.Collections.Generic;

                public static class C
                {
                    public static IEnumerable<IDisposable> M(IDisposable[] others)
                    {
                        List<IDisposable> xs = [new Disposable(), System.IO.File.OpenRead(string.Empty)];
                        return xs;
                    }
                }
            }
            """.AssertReplace("List<IDisposable> xs = [new Disposable(), System.IO.File.OpenRead(string.Empty)];", declaration);

        RoslynAssert.Valid(Analyzer, DisposableCode, code);
    }

    [TestCase("public static IDisposable[] M() => [new Disposable()];")]
    [TestCase("public static IDisposable[] M() { return [new Disposable()]; }")]
    public static void CollectionExpressionReturnedDirectly(string method)
    {
        var code = """
            namespace N
            {
                using System;

                public static class C
                {
                    public static IDisposable[] M() => [new Disposable()];
                }
            }
            """.AssertReplace("public static IDisposable[] M() => [new Disposable()];", method);

        RoslynAssert.Valid(Analyzer, DisposableCode, code);
    }

    [TestCase("private readonly IDisposable[] items = [new Disposable(), new Disposable()];")]
    [TestCase("private readonly IDisposable[] items = new IDisposable[] { new Disposable(), new Disposable() };")]
    public static void CollectionExpressionFieldInitializer(string declaration)
    {
        var code = """
            namespace N
            {
                using System;

                public sealed class C : IDisposable
                {
                    private readonly IDisposable[] items = [new Disposable(), new Disposable()];

                    public void Dispose()
                    {
                        foreach (var item in this.items)
                        {
                            item.Dispose();
                        }
                    }
                }
            }
            """.AssertReplace("private readonly IDisposable[] items = [new Disposable(), new Disposable()];", declaration);

        RoslynAssert.Valid(Analyzer, DisposableCode, code);
    }

    [Test]
    public static void CollectionExpressionAssignedToField()
    {
        var code = """
            namespace N
            {
                using System;
                using System.Collections.Generic;

                public sealed class C : IDisposable
                {
                    private readonly List<IDisposable> items;

                    public C()
                    {
                        this.items = [new Disposable(), new Disposable()];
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

        RoslynAssert.Valid(Analyzer, DisposableCode, code);
    }

    [Test]
    public static void ElementOfUsingDisposableCollectionExpression()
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

        RoslynAssert.Valid(Analyzer, DisposableCode, DisposableBagCode, code);
    }

    [TestCase("new Composite([new Disposable()])")]
    [TestCase("new Composite(new System.IDisposable[] { new Disposable() })")]
    [TestCase("new Composite(new Disposable(), System.IO.File.OpenRead(string.Empty))")]
    public static void CollectionExpressionPassedToWrapper(string expression)
    {
        var code = """
            namespace N
            {
                public static class C
                {
                    public static void M()
                    {
                        using var composite = new Composite([new Disposable()]);
                    }
                }
            }
            """.AssertReplace("new Composite([new Disposable()])", expression);

        RoslynAssert.Valid(Analyzer, DisposableCode, CompositeCode, code);
    }

    [TestCase("IDisposable[]", "IDisposable[]", "this.items = items;")]
    [TestCase("System.Collections.Generic.List<IDisposable>", "System.Collections.Generic.List<IDisposable>", "this.items = items;")]
    [TestCase("IDisposable[]", "System.Collections.Generic.List<IDisposable>", "this.items = [.. items];")]
    [TestCase("IDisposable[]", "ReadOnlySpan<IDisposable>", "this.items = [.. items];")]
    [TestCase("System.Collections.Generic.List<IDisposable>", "System.Collections.Generic.IEnumerable<IDisposable>", "this.items = [.. items];")]
    public static void ParamsCollectionStoredByWrapper(string fieldType, string parameterType, string assignment)
    {
        var composite = CompositeCode.AssertReplace("private readonly IDisposable[] items;", $"private readonly {fieldType} items;")
                                     .AssertReplace("params IDisposable[] items", $"params {parameterType} items")
                                     .AssertReplace("this.items = items;", assignment);
        var code = """
            namespace N
            {
                using System.IO;

                public static class C
                {
                    public static void M()
                    {
                        using var composite = new Composite(new Disposable(), File.OpenRead(string.Empty));
                    }
                }
            }
            """;

        RoslynAssert.Valid(Analyzer, DisposableCode, composite, code);
    }

    [Test]
    public static void CompositeDisposableCollectionExpression()
    {
        var code = """
            namespace N
            {
                using System;
                using System.IO;
                using System.Reactive.Disposables;

                public sealed class C : IDisposable
                {
                    private readonly CompositeDisposable disposable;

                    public C()
                    {
                        this.disposable = [File.OpenRead(string.Empty), File.OpenRead(string.Empty)];
                    }

                    public void Dispose()
                    {
                        this.disposable.Dispose();
                    }
                }
            }
            """;

        RoslynAssert.Valid(Analyzer, code, settings: LibrarySettings.Reactive);
    }
}
