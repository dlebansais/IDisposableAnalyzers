namespace IDisposableAnalyzers.Test.IDISP004DoNotIgnoreCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid
{
    private const string CopyingCompositeCode = """
        namespace N
        {
            using System;
            using System.Collections.Generic;
            using System.Collections.Immutable;
            using System.Linq;

            public sealed class Composite : IDisposable
            {
                private readonly IReadOnlyList<IDisposable> items;

                public Composite(params IDisposable[] items)
                {
                    this.items = items.ToArray();
                }

                public IDisposable First => this.items.First();

                public ImmutableArray<IDisposable> Snapshot => this.items.ToImmutableArray();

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

    [TestCase("ImmutableArray<IDisposable>", "ImmutableArray.Create<IDisposable>(new Disposable())")]
    [TestCase("ImmutableArray<IDisposable>", "ImmutableArray.Create<IDisposable>(new Disposable(), System.IO.File.OpenRead(string.Empty))")]
    [TestCase("ImmutableList<IDisposable>", "ImmutableList.Create<IDisposable>(new Disposable())")]
    [TestCase("ImmutableHashSet<IDisposable>", "ImmutableHashSet.Create<IDisposable>(new Disposable())")]
    [TestCase("ImmutableArray<IDisposable>", "[new Disposable()]")]
    public static void CreatedStoredInImmutableCollectionField(string fieldType, string value)
    {
        var code = """
            namespace N
            {
                using System;
                using System.Collections.Immutable;

                public sealed class C : IDisposable
                {
                    private readonly ImmutableArray<IDisposable> items;

                    public C()
                    {
                        this.items = ImmutableArray.Create<IDisposable>(new Disposable());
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
            """.AssertReplace("ImmutableArray<IDisposable>", fieldType)
               .AssertReplace("ImmutableArray.Create<IDisposable>(new Disposable())", value);

        RoslynAssert.Valid(Analyzer, DisposableCode, code);
    }

    [TestCase("params IDisposable[] items", "items.ToArray()")]
    [TestCase("params IDisposable[] items", "items.ToList()")]
    [TestCase("params IDisposable[] items", "items.ToImmutableArray()")]
    [TestCase("params IDisposable[] items", "items")]
    [TestCase("params ReadOnlySpan<IDisposable> items", "items.ToArray()")]
    [TestCase("params ReadOnlySpan<IDisposable> items", "[.. items]")]
    [TestCase("params IEnumerable<IDisposable> items", "items.ToList()")]
    [TestCase("params List<IDisposable> items", "items")]
    public static void CreatedPassedToWrapperThatCopiesTheCollection(string parameter, string value)
    {
        var composite = CopyingCompositeCode.AssertReplace("params IDisposable[] items", parameter)
                                            .AssertReplace("items.ToArray()", value);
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

    [TestCase("new System.IDisposable[] { new Disposable() }")]
    [TestCase("new[] { new Disposable() }")]
    [TestCase("[new Disposable()]")]
    public static void CreatedInCollectionPassedToWrapperInUsing(string argument)
    {
        var code = """
            namespace N
            {
                public static class C
                {
                    public static void M()
                    {
                        using var composite = new Composite(new System.IDisposable[] { new Disposable() });
                    }
                }
            }
            """.AssertReplace("new System.IDisposable[] { new Disposable() }", argument);

        RoslynAssert.Valid(Analyzer, DisposableCode, CopyingCompositeCode.AssertReplace("items.ToArray()", "items"), code);
    }
}
