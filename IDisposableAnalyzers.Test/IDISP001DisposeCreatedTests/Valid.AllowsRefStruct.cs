namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid<T>
{
    [Test]
    public static void UsingNewAllowsRefStructTypeParameter()
    {
        var code = """
            namespace N;

            using System;

            public static class C
            {
                public static void M<T>()
                    where T : IDisposable, new(), allows ref struct
                {
                    using var t = new T();
                }
            }
            """;

        RoslynAssert.Valid(Analyzer, Descriptor, code);
    }

    [Test]
    public static void NewAllowsRefStructTypeParameterDisposed()
    {
        var code = """
            namespace N;

            using System;

            public static class C
            {
                public static void M<T>()
                    where T : IDisposable, new(), allows ref struct
                {
                    var t = new T();
                    t.Dispose();
                }
            }
            """;

        RoslynAssert.Valid(Analyzer, Descriptor, code);
    }

    [Test]
    public static void NewAllowsRefStructTypeParameterReturned()
    {
        var code = """
            namespace N;

            using System;

            public static class C
            {
                public static T Create<T>()
                    where T : IDisposable, new(), allows ref struct
                {
                    var t = new T();
                    return t;
                }
            }
            """;

        RoslynAssert.Valid(Analyzer, Descriptor, code);
    }

    [Test]
    public static void NewAllowsRefStructTypeParameterWithoutDisposableConstraint()
    {
        var code = """
            namespace N;

            public static class C
            {
                public static void M<T>()
                    where T : new(), allows ref struct
                {
                    var t = new T();
                }
            }
            """;

        RoslynAssert.Valid(Analyzer, Descriptor, code);
    }
}
