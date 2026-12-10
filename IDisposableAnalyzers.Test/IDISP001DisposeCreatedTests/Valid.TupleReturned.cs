namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using System.Linq;
using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid<T>
{
    [TestCase("(Disposable, Disposable) Create() => (new Disposable(), new Disposable());")]
    [TestCase("System.Tuple<Disposable, Disposable> Create() => System.Tuple.Create(new Disposable(), new Disposable());")]
    [TestCase("(Disposable First, Disposable Second) Create() => (new Disposable(), new Disposable());")]
    public static void ReturnedTupleElementsDisposed(string method)
    {
        var code = """
            namespace N
            {
                                public static class C
                {
                    public static void M()
                    {
                        var pair = Create();
                        pair.Item1.Dispose();
                        pair.Item2.Dispose();
                    }

                    private static (Disposable, Disposable) Create() => (new Disposable(), new Disposable());
                }
            }
            """.AssertReplace("(Disposable, Disposable) Create() => (new Disposable(), new Disposable());", method);
        RoslynAssert.Valid(Analyzer, Disposable, code);
    }

    [Test]
    public static void AwaitedReturnedTupleElementsDisposed()
    {
        var code = """
            namespace N
            {
                using System.Threading.Tasks;

                public static class C
                {
                    public static async Task M()
                    {
                        var pair = await CreateAsync();
                        pair.Item1.Dispose();
                        pair.Item2.Dispose();
                    }

                    private static async Task<(Disposable, Disposable)> CreateAsync()
                    {
                        await Task.Delay(1);
                        return (new Disposable(), new Disposable());
                    }
                }
            }
            """;
        RoslynAssert.Valid(Analyzer, Disposable, code);
    }

    [Test]
    public static void ReturnedTupleOfCachedFields()
    {
        var code = """
            namespace N
            {
                public class C
                {
                    private readonly Disposable first = new();
                    private readonly Disposable second = new();

                    public void M()
                    {
                        var pair = this.Create();
                        pair.Item1.ToString();
                    }

                    private (Disposable, Disposable) Create() => (this.first, this.second);
                }
            }
            """;
        RoslynAssert.Valid(Analyzer, Disposable, code);
    }

    [Test]
    public static void ReturnedTupleOfParameters()
    {
        var code = """
            namespace N
            {
                public static class C
                {
                    public static void M(Disposable first, Disposable second)
                    {
                        var pair = Pass(first, second);
                        pair.Item1.ToString();
                    }

                    private static (Disposable, Disposable) Pass(Disposable a, Disposable b) => (a, b);
                }
            }
            """;
        RoslynAssert.Valid(Analyzer, Disposable, code);
    }

    [Test]
    public static void ReturnedTupleElementCreatedInOneReturnOnly()
    {
        var code = """
            namespace N
            {
                public class C
                {
                    private readonly Disposable cached = new();

                    public void M(bool b)
                    {
                        var pair = this.Create(b);
                        pair.Item1.Dispose();
                    }

                    private (Disposable, Disposable) Create(bool b)
                    {
                        if (b)
                        {
                            return (new Disposable(), this.cached);
                        }

                        return (this.cached, this.cached);
                    }
                }
            }
            """;
        RoslynAssert.Valid(Analyzer, Disposable, code);
    }

    [TestCase("return pair;")]
    [TestCase("return Consume(pair);")]
    public static void ReturnedTupleHandedOff(string statement)
    {
        var code = """
            namespace N
            {
                public static class C
                {
                    public static object M()
                    {
                        var pair = Create();
                        return pair;
                    }

                    private static (Disposable, Disposable) Create() => (new Disposable(), new Disposable());

                    private static object Consume((Disposable, Disposable) pair) => pair;
                }
            }
            """.AssertReplace("return pair;", statement);
        RoslynAssert.Valid(Analyzer, Disposable, code);
    }

    [Test]
    public static void ReturnedLongSystemTupleRest()
    {
        var code = """
            namespace N
            {
                using System;

                public static class C
                {
                    public static void M()
                    {
                        var pair = Create();
                        pair.Item1.ToString();
                    }

                    private static Tuple<int, int, int, int, int, int, int, Tuple<Disposable>> Create() => Tuple.Create(1, 2, 3, 4, 5, 6, 7, new Disposable());
                }
            }
            """;
        RoslynAssert.Valid(Analyzer, Disposable, code);
    }

    [TestCase("var pair = Factory.Find();")]
    [TestCase("var pair = Factory.Self();")]
    [TestCase("var pair = Factory.Generic(disposable, disposable);")]
    [TestCase("var pair = disposable.Twice();")]
    [TestCase("var pair = Factory.Mixed(); pair.Item1.Dispose();")]
    [TestCase("var pair = Factory.Create(); pair.Item1.Dispose(); pair.Item2.Dispose();")]
    public static void ReturnedTupleFromMethodWithoutSource(string statement)
    {
        var code = """
            namespace N
            {
                using BinaryReference;

                public static class C
                {
                    public static void M(Disposable disposable)
                    {
                        var pair = Factory.Find();
                        pair.ToString();
                    }
                }
            }
            """.AssertReplace("var pair = Factory.Find();", statement);
        RoslynAssert.Valid(Analyzer, code, settings: Settings.Default.WithMetadataReferences(x => x.Append(TupleFactory.Reference)));
    }

    [Test]
    public static void ReturnedTupleFromGenericFactoryWithoutSource()
    {
        var code = """
            namespace N
            {
                using BinaryReference;

                public static class C
                {
                    public static void M(IFactory<(Disposable, int)> factory)
                    {
                        var pair = factory.Get();
                        pair.ToString();
                    }
                }
            }
            """;
        RoslynAssert.Valid(Analyzer, code, settings: Settings.Default.WithMetadataReferences(x => x.Append(TupleFactory.Reference)));
    }
}
