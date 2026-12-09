namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    internal static class WrappingOperator
    {
        private static readonly LocalDeclarationAnalyzer Analyzer = new();
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP001DisposeCreated);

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

                public static Wrapper Wrap(Stream stream) => new(stream);

                public void Dispose() => this.stream.Dispose();
            }
            """;

        [TestCase("var result = wrapper + stream;")]
        [TestCase("var result = (Wrapper)stream;")]
        [TestCase("var result = Wrapper.Wrap(stream);")]
        public static void ResultNotDisposed(string statement)
        {
            var code = """
                namespace N;

                using System.IO;

                public static class C
                {
                    public static void M(Wrapper wrapper)
                    {
                        var stream = File.OpenRead(string.Empty);
                        ↓var result = wrapper + stream;
                    }
                }
                """.AssertReplace("var result = wrapper + stream;", statement);

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, WrappingOperatorsCode, code);
        }

        [Test]
        public static void OperatorThatDoesNotWrap()
        {
            var code = """
                namespace N;

                using System;
                using System.IO;

                public sealed class Wrapper : IDisposable
                {
                    public static Wrapper operator +(Wrapper wrapper, Stream stream) => new();

                    public void Dispose()
                    {
                    }
                }

                public static class C
                {
                    public static void M(Wrapper wrapper)
                    {
                        ↓var stream = File.OpenRead(string.Empty);
                        using var result = wrapper + stream;
                    }
                }
                """;

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }
    }
}
