namespace IDisposableAnalyzers.Test.IDISP004DoNotIgnoreCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    internal static class PrimaryConstructor
    {
        private static readonly CreationAnalyzer Analyzer = new();
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP004DoNotIgnoreCreated);

        [Test]
        public static void ReaderDoesNotOwnArgument()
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
                """;
            var code = """
                namespace N
                {
                    using System.IO;

                    public class C
                    {
                        public int M(string fileName) => new Reader(↓File.OpenRead(fileName)).Read();
                    }
                }
                """;
            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, reader, code);
        }

        [TestCase("public int Read() => stream.ReadByte(); public void Dispose() { }")]
        [TestCase("private readonly Stream inner = stream; public int Read() => this.inner.ReadByte(); public void Dispose() { }")]
        [TestCase("private Stream Inner { get; } = stream; public int Read() => this.Inner.ReadByte(); public void Dispose() { }")]
        public static void WrapperDoesNotOwnArgument(string members)
        {
            var wrapper = """
                namespace N
                {
                    using System;
                    using System.IO;

                    public sealed class Wrapper(Stream stream) : IDisposable
                    {
                        public int Read() => stream.ReadByte(); public void Dispose() { }
                    }
                }
                """.AssertReplace("public int Read() => stream.ReadByte(); public void Dispose() { }", members);
            var code = """
                namespace N
                {
                    using System.IO;

                    public sealed class C
                    {
                        public void M(string fileName)
                        {
                            using var wrapper = new Wrapper(↓File.OpenRead(fileName));
                        }
                    }
                }
                """;
            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, wrapper, code);
        }

        [Test]
        public static void RecordWithPrivatePropertyDoesNotOwnArgument()
        {
            var wrapper = """
                namespace N
                {
                    using System;
                    using System.IO;

                    public sealed record Wrapper(Stream Stream) : IDisposable
                    {
                        private Stream Stream { get; } = Stream;

                        public int Read() => this.Stream.ReadByte();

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

                    public sealed class C
                    {
                        public void M(string fileName)
                        {
                            using var wrapper = new Wrapper(↓File.OpenRead(fileName));
                        }
                    }
                }
                """;
            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, wrapper, code);
        }
    }
}
