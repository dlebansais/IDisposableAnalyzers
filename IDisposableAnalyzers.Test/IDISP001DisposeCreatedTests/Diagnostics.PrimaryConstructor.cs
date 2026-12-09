namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    internal static class PrimaryConstructor
    {
        private static readonly LocalDeclarationAnalyzer Analyzer = new();
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP001DisposeCreated);

        [TestCase("public int Read() => stream.ReadByte();")]
        [TestCase("private readonly Stream inner = stream; public int Read() => this.inner.ReadByte();")]
        public static void LocalPassedToReader(string members)
        {
            var reader = """
                namespace N
                {
                    using System.IO;

                    public sealed class Reader(Stream stream)
                    {
                        public int Read() => stream.ReadByte();
                    }
                }
                """.AssertReplace("public int Read() => stream.ReadByte();", members);
            var code = """
                namespace N
                {
                    using System.IO;

                    public class C
                    {
                        public int M(string fileName)
                        {
                            ↓var stream = File.OpenRead(fileName);
                            var reader = new Reader(stream);
                            return reader.Read();
                        }
                    }
                }
                """;
            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, reader, code);
        }

        [Test]
        public static void LocalPassedToWrapperThatDoesNotDisposeIt()
        {
            var wrapper = """
                namespace N
                {
                    using System;
                    using System.IO;

                    public sealed class Wrapper(Stream stream) : IDisposable
                    {
                        public int Read() => stream.ReadByte();

                        public void Dispose()
                        {
                        }
                    }
                }
                """;
            var code = """
                namespace N
                {
                    using System.IO;

                    public class C
                    {
                        public int M(string fileName)
                        {
                            ↓var stream = File.OpenRead(fileName);
                            using var wrapper = new Wrapper(stream);
                            return wrapper.Read();
                        }
                    }
                }
                """;
            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, wrapper, code);
        }
    }
}
