namespace IDisposableAnalyzers.Test.IDISP004DoNotIgnoreCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid
{
    private const string BlockFluent = """
        namespace N;

        using System;

        public static class E
        {
            extension<T>(T item)
                where T : IDisposable
            {
                public T Fluent() => item;
            }
        }
        """;

    private const string ClassicFluent = """
        namespace N;

        using System;

        public static class E
        {
            public static T Fluent<T>(this T item)
                where T : IDisposable
                => item;
        }
        """;

    [TestCase("using var stream = E.Fluent(File.OpenRead(string.Empty));")]
    [TestCase("using (E.Fluent(File.OpenRead(string.Empty))) { }")]
    public static void StaticFormFluentDisposed(string statement)
    {
        var code = """
            namespace N;

            using System.IO;

            public static class C
            {
                public static void M()
                {
                    using var stream = E.Fluent(File.OpenRead(string.Empty));
                }
            }
            """.AssertReplace("using var stream = E.Fluent(File.OpenRead(string.Empty));", statement);

        RoslynAssert.Valid(Analyzer, BlockFluent, code);
        RoslynAssert.Valid(Analyzer, ClassicFluent, code);
    }

    [Test]
    public static void StaticFormFluentReturned()
    {
        var code = """
            namespace N;

            using System.IO;

            public static class C
            {
                public static Stream M() => E.Fluent(File.OpenRead(string.Empty));
            }
            """;

        RoslynAssert.Valid(Analyzer, BlockFluent, code);
        RoslynAssert.Valid(Analyzer, ClassicFluent, code);
    }
}
