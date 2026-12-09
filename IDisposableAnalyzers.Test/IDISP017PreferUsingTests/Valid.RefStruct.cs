namespace IDisposableAnalyzers.Test.IDISP017PreferUsingTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid
{
    [Test]
    public static void ClassWithPatternDisposeNotIDisposable()
    {
        var code = """
            namespace N;

            public sealed class C
            {
                public void Dispose()
                {
                }

                public static void M()
                {
                    var c = new C();
                    c.Dispose();
                }
            }
            """;

        RoslynAssert.Valid(Analyzer, code);
    }

    [Test]
    public static void StructWithPatternDisposeNotIDisposable()
    {
        var code = """
            namespace N;

            public struct S
            {
                public void Dispose()
                {
                }

                public static void M()
                {
                    var s = new S();
                    s.Dispose();
                }
            }
            """;

        RoslynAssert.Valid(Analyzer, code);
    }

    [Test]
    public static void RefStructWithExtensionDispose()
    {
        var code = """
            namespace N;

            public ref struct P
            {
            }

            public static class PExt
            {
                public static void Dispose(this P p)
                {
                }
            }

            public static class C
            {
                public static void M()
                {
                    var p = new P();
                    p.Dispose();
                }
            }
            """;

        RoslynAssert.Valid(Analyzer, code);
    }

    [Test]
    public static void RefStructWithDisposeTakingArgument()
    {
        var code = """
            namespace N;

            public ref struct P
            {
                public void Dispose(bool disposing)
                {
                }
            }

            public static class C
            {
                public static void M()
                {
                    var p = new P();
                    p.Dispose(true);
                }
            }
            """;

        RoslynAssert.Valid(Analyzer, code);
    }
}
