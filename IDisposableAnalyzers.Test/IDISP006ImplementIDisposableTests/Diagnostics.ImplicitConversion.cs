namespace IDisposableAnalyzers.Test.IDISP006ImplementIDisposableTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    internal static class ImplicitConversion
    {
        private const string Bar = """
            namespace N
            {
                using System;
                using System.IO;

                public sealed class Bar : IDisposable
                {
                    public Bar(Stream stream)
                    {
                        this.Stream = stream;
                    }

                    public Stream Stream { get; }

                    public static implicit operator Bar(Stream stream) => new Bar(stream);

                    public void Dispose()
                    {
                    }
                }
            }
            """;

        [Test]
        public static void ConversionOfInjectedFieldNotDisposable()
        {
            var code = """
                namespace N
                {
                    using System.IO;

                    public sealed class C
                    {
                        ↓private readonly Bar bar;

                        public C(Stream stream)
                        {
                            this.bar = stream;
                        }

                        public int M() => this.bar.Stream.ReadByte();
                    }
                }
                """;

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, Bar, code);
        }
    }
}
