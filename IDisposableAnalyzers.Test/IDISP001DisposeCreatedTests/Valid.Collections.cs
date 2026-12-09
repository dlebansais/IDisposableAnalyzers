namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid<T>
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

    [TestCase("ImmutableArray<IDisposable>", "ImmutableArray.Create<IDisposable>(d)")]
    [TestCase("ImmutableArray<IDisposable>", "ImmutableArray.Create<IDisposable>(d, System.IO.File.OpenRead(string.Empty))")]
    [TestCase("ImmutableList<IDisposable>", "ImmutableList.Create<IDisposable>(d)")]
    [TestCase("ImmutableHashSet<IDisposable>", "ImmutableHashSet.Create<IDisposable>(d)")]
    [TestCase("ImmutableArray<IDisposable>", "[d]")]
    public static void LocalStoredInImmutableCollectionField(string fieldType, string value)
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
                        var d = new Disposable();
                        this.items = ImmutableArray.Create<IDisposable>(d);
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
               .AssertReplace("ImmutableArray.Create<IDisposable>(d)", value);

        RoslynAssert.Valid(Analyzer, Disposable, code);
    }

    [TestCase("params IDisposable[] items", "items.ToArray()")]
    [TestCase("params IDisposable[] items", "items.ToList()")]
    [TestCase("params IDisposable[] items", "items.ToImmutableArray()")]
    [TestCase("params IDisposable[] items", "items")]
    [TestCase("params ReadOnlySpan<IDisposable> items", "items.ToArray()")]
    [TestCase("params ReadOnlySpan<IDisposable> items", "[.. items]")]
    [TestCase("params IEnumerable<IDisposable> items", "items.ToList()")]
    public static void LocalPassedToWrapperThatCopiesTheCollection(string parameter, string value)
    {
        var composite = CopyingCompositeCode.AssertReplace("params IDisposable[] items", parameter)
                                            .AssertReplace("items.ToArray()", value);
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

        RoslynAssert.Valid(Analyzer, Disposable, composite, code);
    }

    [TestCase("new System.IDisposable[] { d }")]
    [TestCase("new[] { d }")]
    [TestCase("[d]")]
    [TestCase("new System.IDisposable[] { d, System.IO.File.OpenRead(string.Empty) }")]
    public static void LocalInCollectionPassedToWrapperInUsing(string argument)
    {
        var code = """
            namespace N
            {
                public static class C
                {
                    public static void M()
                    {
                        var d = new Disposable();
                        using var composite = new Composite(new System.IDisposable[] { d });
                    }
                }
            }
            """.AssertReplace("new System.IDisposable[] { d }", argument);

        RoslynAssert.Valid(Analyzer, Disposable, CopyingCompositeCode.AssertReplace("items.ToArray()", "items"), code);
    }
}
