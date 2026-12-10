namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using System.Linq;
using Gu.Roslyn.Asserts;
using NUnit.Framework;

// ReSharper disable once UnusedTypeParameter
internal static partial class Valid<T>
{
    [TestCase("var (a, b) = Create();")]
    [TestCase("(var a, var b) = Create();")]
    public static void DeconstructedReturnedLocalsDisposed(string statement)
    {
        var code = """
            namespace N
            {
                public static class C
                {
                    public static void M()
                    {
                        var (a, b) = Create();
                        a.Dispose();
                        b.Dispose();
                    }

                    private static (Disposable, Disposable) Create() => (new Disposable(), new Disposable());
                }
            }
            """.AssertReplace("var (a, b) = Create();", statement);
        RoslynAssert.Valid(Analyzer, Disposable, code);
    }

    [Test]
    public static void DeconstructedSystemTupleLocalsDisposed()
    {
        var code = """
            namespace N
            {
                using System;

                public static class C
                {
                    public static void M()
                    {
                        var (a, b) = Tuple.Create(new Disposable(), new Disposable());
                        a.Dispose();
                        b.Dispose();
                    }
                }
            }
            """;
        RoslynAssert.Valid(Analyzer, Disposable, code);
    }

    [Test]
    public static void DeconstructedReturnedLocalsInUsing()
    {
        var code = """
            namespace N
            {
                public static class C
                {
                    public static void M()
                    {
                        var (a, b) = Create();
                        using (a)
                        using (b)
                        {
                        }
                    }

                    private static (Disposable, Disposable) Create() => (new Disposable(), new Disposable());
                }
            }
            """;
        RoslynAssert.Valid(Analyzer, Disposable, code);
    }

    [Test]
    public static void DeconstructedReturnedLocalsReturned()
    {
        var code = """
            namespace N
            {
                public static class C
                {
                    public static (Disposable, Disposable) M()
                    {
                        var (a, b) = Create();
                        return (a, b);
                    }

                    private static (Disposable, Disposable) Create() => (new Disposable(), new Disposable());
                }
            }
            """;
        RoslynAssert.Valid(Analyzer, Disposable, code);
    }

    [Test]
    public static void DeconstructedReturnedCachedElements()
    {
        var code = """
            namespace N
            {
                public class C
                {
                    private readonly Disposable cached = new();

                    public void M()
                    {
                        var (a, b) = this.Get();
                        a.ToString();
                        b.ToString();
                    }

                    private (Disposable, Disposable) Get() => (this.cached, this.cached);
                }
            }
            """;
        RoslynAssert.Valid(Analyzer, Disposable, code);
    }

    [Test]
    public static void DeconstructedReturnedOtherPositionCreated()
    {
        var code = """
            namespace N
            {
                public class C
                {
                    private readonly Disposable cached = new();

                    public void M()
                    {
                        var (a, b) = this.Create();
                        a.ToString();
                        b.Dispose();
                    }

                    private (Disposable, Disposable) Create() => (this.cached, new Disposable());
                }
            }
            """;
        RoslynAssert.Valid(Analyzer, Disposable, code);
    }

    [TestCase("Factory.Find()")]
    [TestCase("Factory.Generic(1, 2)")]
    public static void DeconstructedMethodWithoutSourceNotCreating(string expression)
    {
        var code = """
            namespace N
            {
                using BinaryReference;

                public static class C
                {
                    public static void M()
                    {
                        var (a, b) = Factory.Find();
                        a.ToString();
                        b.ToString();
                    }
                }
            }
            """.AssertReplace("Factory.Find()", expression);
        RoslynAssert.Valid(Analyzer, Descriptor, code, settings: Settings.Default.WithMetadataReferences(x => x.Append(TupleFactory.Reference)));
    }
}
