namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

// ReSharper disable once UnusedTypeParameter
internal static partial class Valid<T>
{
    [TestCase("var (a, b) = (new Disposable(), new Disposable());")]
    [TestCase("(var a, var b) = (new Disposable(), new Disposable());")]
    [TestCase("var (n, (a, b)) = (1, (new Disposable(), new Disposable()));")]
    public static void DeconstructedLocalsDisposed(string statement)
    {
        var code = """
            namespace N
            {
                public static class C
                {
                    public static void M()
                    {
                        var (a, b) = (new Disposable(), new Disposable());
                        a.Dispose();
                        b.Dispose();
                    }
                }
            }
            """.AssertReplace("var (a, b) = (new Disposable(), new Disposable());", statement);
        RoslynAssert.Valid(Analyzer, Disposable, code);
    }

    [Test]
    public static void DeconstructedLocalsReturned()
    {
        var code = """
            namespace N
            {
                public static class C
                {
                    public static (Disposable, Disposable) M()
                    {
                        var (a, b) = (new Disposable(), new Disposable());
                        return (a, b);
                    }
                }
            }
            """;
        RoslynAssert.Valid(Analyzer, Disposable, code);
    }

    [Test]
    public static void DeconstructedLocalsInUsing()
    {
        var code = """
            namespace N
            {
                public static class C
                {
                    public static void M()
                    {
                        var (a, b) = (new Disposable(), new Disposable());
                        using (a)
                        using (b)
                        {
                        }
                    }
                }
            }
            """;
        RoslynAssert.Valid(Analyzer, Disposable, code);
    }
}
