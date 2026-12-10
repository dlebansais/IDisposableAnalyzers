namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid<T>
{
    [TestCase("(new Disposable(), new Disposable())")]
    [TestCase("((new Disposable(), new Disposable()))")]
    [TestCase("Tuple.Create(new Disposable(), new Disposable())")]
    [TestCase("new Tuple<Disposable, Disposable>(new Disposable(), new Disposable())")]
    public static void TupleElementsDisposed(string expression)
    {
        var code = """
            namespace N
            {
                using System;

                public static class C
                {
                    public static void M()
                    {
                        var pair = (new Disposable(), new Disposable());
                        pair.Item1.Dispose();
                        (pair.Item2 as IDisposable).Dispose();
                    }
                }
            }
            """.AssertReplace("(new Disposable(), new Disposable())", expression);
        RoslynAssert.Valid(Analyzer, Disposable, code);
    }

    [TestCase("Tuple.Create(1, 2, 3, 4, 5, 6, 7, new Disposable())")]
    [TestCase("new Tuple<int, int, int, int, int, int, int, Tuple<Disposable>>(1, 2, 3, 4, 5, 6, 7, Tuple.Create(new Disposable()))")]
    public static void LongSystemTupleRestDisposed(string expression)
    {
        var code = """
            namespace N
            {
                using System;

                public static class C
                {
                    public static void M()
                    {
                        var pair = Tuple.Create(1, 2, 3, 4, 5, 6, 7, new Disposable());
                        pair.Rest.Item1.Dispose();
                    }
                }
            }
            """.AssertReplace("Tuple.Create(1, 2, 3, 4, 5, 6, 7, new Disposable())", expression);
        RoslynAssert.Valid(Analyzer, Disposable, code);
    }

    [TestCase("var pair = (First: new Disposable(), Second: new Disposable());")]
    [TestCase("(Disposable First, Disposable Second) pair = (new Disposable(), new Disposable());")]
    public static void TupleNamedElementsDisposed(string declaration)
    {
        var code = """
            namespace N
            {
                using System;

                public static class C
                {
                    public static void M()
                    {
                        var pair = (First: new Disposable(), Second: new Disposable());
                        pair.First.Dispose();
                        (pair.Second as IDisposable)?.Dispose();
                    }
                }
            }
            """.AssertReplace("var pair = (First: new Disposable(), Second: new Disposable());", declaration);
        RoslynAssert.Valid(Analyzer, Disposable, code);
    }

    [Test]
    public static void TupleElementDisposedOnBothBranches()
    {
        var code = """
            namespace N
            {
                public static class C
                {
                    public static void M(bool condition)
                    {
                        var pair = (new Disposable(), new Disposable());
                        if (condition)
                        {
                            pair.Item1.Dispose();
                        }
                        else
                        {
                            pair.Item1.Dispose();
                        }

                        pair.Item2.Dispose();
                    }
                }
            }
            """;
        RoslynAssert.Valid(Analyzer, Disposable, code);
    }

    [Test]
    public static void TupleNonDisposableElementIgnored()
    {
        var code = """
            namespace N
            {
                using System.IO;

                public static class C
                {
                    public static long M(string fileName)
                    {
                        var pair = (File.OpenRead(fileName), 1);
                        pair.Item1.Dispose();
                        return pair.Item2;
                    }
                }
            }
            """;
        RoslynAssert.Valid(Analyzer, Disposable, code);
    }

    [TestCase("(Disposable, Disposable)", "(new Disposable(), new Disposable())")]
    [TestCase("System.Tuple<Disposable, Disposable>", "System.Tuple.Create(new Disposable(), new Disposable())")]
    public static void TupleReturned(string type, string expression)
    {
        var code = """
            namespace N
            {
                public static class C
                {
                    public static (Disposable, Disposable) M()
                    {
                        var pair = (new Disposable(), new Disposable());
                        return pair;
                    }
                }
            }
            """.AssertReplace("(Disposable, Disposable)", type)
               .AssertReplace("(new Disposable(), new Disposable())", expression);
        RoslynAssert.Valid(Analyzer, Disposable, code);
    }

    [Test]
    public static void TuplePassedToMethod()
    {
        var code = """
            namespace N
            {
                public static class C
                {
                    public static void M()
                    {
                        var pair = (new Disposable(), new Disposable());
                        Consume(pair);
                    }

                    private static void Consume((Disposable, Disposable) pair)
                    {
                        pair.Item1.Dispose();
                        pair.Item2.Dispose();
                    }
                }
            }
            """;
        RoslynAssert.Valid(Analyzer, Disposable, code);
    }

    [Test]
    public static void TupleAssignedToField()
    {
        var code = """
            namespace N
            {
                using System;

                public sealed class C : IDisposable
                {
                    private (Disposable, Disposable) pair;

                    public void M()
                    {
                        var pair = (new Disposable(), new Disposable());
                        this.pair = pair;
                    }

                    public void Dispose()
                    {
                        this.pair.Item1?.Dispose();
                        this.pair.Item2?.Dispose();
                    }
                }
            }
            """;
        RoslynAssert.Valid(Analyzer, Disposable, code);
    }

    [Test]
    public static void TupleCapturedByLambda()
    {
        var code = """
            namespace N
            {
                using System;

                public static class C
                {
                    public static Func<string> M()
                    {
                        var pair = (new Disposable(), new Disposable());
                        return () => pair.ToString();
                    }
                }
            }
            """;
        RoslynAssert.Valid(Analyzer, Disposable, code);
    }

    [Test]
    public static void TupleDeconstructedIntoNewLocals()
    {
        var code = """
            namespace N
            {
                public static class C
                {
                    public static void M()
                    {
                        var pair = (new Disposable(), new Disposable());
                        var (a, b) = pair;
                        a.Dispose();
                        b.Dispose();
                    }
                }
            }
            """;
        RoslynAssert.Valid(Analyzer, Disposable, code);
    }

    [Test]
    public static void TupleDeconstructedIntoExistingLocals()
    {
        var code = """
            namespace N
            {
                public static class C
                {
                    public static void M()
                    {
                        Disposable a;
                        Disposable b;
                        var pair = (new Disposable(), new Disposable());
                        (a, b) = pair;
                        a.Dispose();
                        b.Dispose();
                    }
                }
            }
            """;
        RoslynAssert.Valid(Analyzer, Disposable, code);
    }

    [Test]
    public static void TupleElementReturned()
    {
        var code = """
            namespace N
            {
                public static class C
                {
                    public static Disposable M()
                    {
                        var pair = (new Disposable(), new Disposable());
                        pair.Item2.Dispose();
                        return pair.Item1;
                    }
                }
            }
            """;
        RoslynAssert.Valid(Analyzer, Disposable, code);
    }

    [Test]
    public static void TupleElementWrapped()
    {
        var code = """
            namespace N
            {
                using System.IO;

                public static class C
                {
                    public static string M(string fileName)
                    {
                        var pair = (File.OpenRead(fileName), File.OpenRead(fileName));
                        pair.Item2.Dispose();
                        using var reader = new StreamReader(pair.Item1);
                        return reader.ReadToEnd();
                    }
                }
            }
            """;
        RoslynAssert.Valid(Analyzer, Disposable, code);
    }
}
