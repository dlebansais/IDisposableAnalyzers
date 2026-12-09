namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid<T>
{
    private const string WrappingOperatorsCode = """
        namespace N;

        using System;
        using System.IO;

        public sealed class Wrapper : IDisposable
        {
            private readonly Stream stream;

            public Wrapper(Stream stream)
            {
                this.stream = stream;
            }

            public static Wrapper operator +(Wrapper wrapper, Stream stream) => new(stream);

            public static Wrapper operator !(Wrapper wrapper) => wrapper;

            public static explicit operator Wrapper(Stream stream) => new(stream);

            public static Wrapper Wrap(Stream stream) => new(stream);

            public void Dispose() => this.stream.Dispose();
        }
        """;

    [TestCase("using var result = wrapper + stream;")]
    [TestCase("using var result = (Wrapper)stream;")]
    [TestCase("using var result = Wrapper.Wrap(stream);")]
    public static void LocalPassedToOperatorThatWrapsIt(string statement)
    {
        var code = """
            namespace N;

            using System.IO;

            public static class C
            {
                public static void M(Wrapper wrapper)
                {
                    var stream = File.OpenRead(string.Empty);
                    using var result = wrapper + stream;
                }
            }
            """.AssertReplace("using var result = wrapper + stream;", statement);

        RoslynAssert.Valid(Analyzer, WrappingOperatorsCode, code);
    }

    [TestCase("return wrapper + stream;")]
    [TestCase("return (Wrapper)stream;")]
    [TestCase("return Wrapper.Wrap(stream);")]
    public static void LocalReturnedInOperatorThatWrapsIt(string statement)
    {
        var code = """
            namespace N;

            using System.IO;

            public static class C
            {
                public static Wrapper M(Wrapper wrapper)
                {
                    var stream = File.OpenRead(string.Empty);
                    return wrapper + stream;
                }
            }
            """.AssertReplace("return wrapper + stream;", statement);

        RoslynAssert.Valid(Analyzer, WrappingOperatorsCode, code);
    }
}
