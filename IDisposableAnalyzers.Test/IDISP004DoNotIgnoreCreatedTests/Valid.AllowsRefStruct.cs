namespace IDisposableAnalyzers.Test.IDISP004DoNotIgnoreCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid
{
    private const string RefStructDisposableCode = """
        namespace N;

        using System;

        public ref struct R : IDisposable
        {
            public void Dispose()
            {
            }
        }
        """;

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

        RoslynAssert.Valid(Analyzer, code);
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

        RoslynAssert.Valid(Analyzer, code);
    }

    [Test]
    public static void UsingAllowsRefStructFactoryResult()
    {
        var code = """
            namespace N;

            using System;

            public static class C
            {
                public static T Create<T>()
                    where T : IDisposable, new(), allows ref struct
                    => new T();

                public static void M()
                {
                    using var r = Create<R>();
                }
            }
            """;

        RoslynAssert.Valid(Analyzer, RefStructDisposableCode, code);
    }
}
