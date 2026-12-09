namespace IDisposableAnalyzers.Test.IDISP004DoNotIgnoreCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    internal static class PartialConstructor
    {
        private static readonly CreationAnalyzer Analyzer = new();
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP004DoNotIgnoreCreated);

        [Test]
        public static void WrapperDoesNotOwnArgument()
        {
            var wrapper = """
                namespace N
                {
                    using System;
                    using System.IO;

                    public sealed partial class Wrapper : IDisposable
                    {
                        private readonly Stream stream;

                        public partial Wrapper(Stream stream);

                        public int Read() => this.stream.ReadByte();

                        public void Dispose()
                        {
                        }
                    }

                    public sealed partial class Wrapper
                    {
                        public partial Wrapper(Stream stream)
                        {
                            this.stream = stream;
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
