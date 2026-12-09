namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    internal static class PartialConstructor
    {
        private static readonly LocalDeclarationAnalyzer Analyzer = new();
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP001DisposeCreated);

        [Test]
        public static void LocalPassedToWrapperThatDoesNotDisposeIt()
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
