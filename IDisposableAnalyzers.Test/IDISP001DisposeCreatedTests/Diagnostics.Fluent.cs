namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    internal static class Fluent
    {
        private static readonly LocalDeclarationAnalyzer Analyzer = new();
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP001DisposeCreated);

        private const string BlockExtensions = """
            namespace N
            {
                using System.IO;

                public static class E
                {
                    extension(Stream stream)
                    {
                        public Stream Fluent() => stream;
                    }
                }
            }
            """;

        private const string ClassicExtensions = """
            namespace N
            {
                using System.IO;

                public static class E
                {
                    public static Stream Fluent(this Stream stream) => stream;
                }
            }
            """;

        private const string Builder = """
            namespace N
            {
                using System;

                public sealed class Builder : IDisposable
                {
                    public Builder Fluent() => this;

                    public void Dispose()
                    {
                    }
                }
            }
            """;

        [TestCase(BlockExtensions)]
        [TestCase(ClassicExtensions)]
        public static void LocalFromExtensionThatReturnsCreatedReceiver(string extensions)
        {
            var code = """
                namespace N
                {
                    using System.IO;

                    public static class C
                    {
                        public static void M()
                        {
                            ↓var stream = new MemoryStream().Fluent();
                        }
                    }
                }
                """;

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, extensions, code);
        }

        [Test]
        public static void LocalFromMethodThatReturnsCreatedThis()
        {
            var code = """
                namespace N
                {
                    public static class C
                    {
                        public static void M()
                        {
                            ↓var builder = new Builder().Fluent();
                        }
                    }
                }
                """;

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, Builder, code);
        }
    }
}
