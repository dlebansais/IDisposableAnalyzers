namespace IDisposableAnalyzers.Test.IDISP004DoNotIgnoreCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    internal static class WrappingOperator
    {
        private static readonly CreationAnalyzer Analyzer = new();
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP004DoNotIgnoreCreated);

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

        [TestCase("_ = ↓wrapper + ↓File.OpenRead(string.Empty);")]
        [TestCase("_ = ↓(Wrapper)↓File.OpenRead(string.Empty);")]
        [TestCase("_ = ↓Wrapper.Wrap(↓File.OpenRead(string.Empty));")]
        [TestCase("↓Wrapper.Wrap(↓File.OpenRead(string.Empty));")]
        public static void ResultIgnored(string statement)
        {
            var code = """
                namespace N;

                using System.IO;

                public static class C
                {
                    public static void M(Wrapper wrapper)
                    {
                        _ = wrapper + ↓File.OpenRead(string.Empty);
                    }
                }
                """.AssertReplace("_ = wrapper + ↓File.OpenRead(string.Empty);", statement);

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, WrappingOperatorsCode, code);
        }
    }
}
