namespace IDisposableAnalyzers.Test.IDISP004DoNotIgnoreCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid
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

            public static explicit operator Wrapper(Stream stream) => new(stream);

            public void Dispose() => this.stream.Dispose();
        }
        """;

    [TestCase("using var result = wrapper + File.OpenRead(string.Empty);")]
    [TestCase("using var result = (Wrapper)File.OpenRead(string.Empty);")]
    public static void CreatedPassedToOperatorThatWrapsIt(string statement)
    {
        var code = """
            namespace N;

            using System.IO;

            public static class C
            {
                public static void M(Wrapper wrapper)
                {
                    using var result = wrapper + File.OpenRead(string.Empty);
                }
            }
            """.AssertReplace("using var result = wrapper + File.OpenRead(string.Empty);", statement);

        RoslynAssert.Valid(Analyzer, WrappingOperatorsCode, code);
    }
}
