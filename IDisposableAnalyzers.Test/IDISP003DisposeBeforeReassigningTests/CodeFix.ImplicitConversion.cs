namespace IDisposableAnalyzers.Test.IDISP003DisposeBeforeReassigningTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class CodeFix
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
        public static void ConversionOfInjectedReassignedNotDisposed()
        {
            var before = """
                namespace N
                {
                    using System;
                    using System.IO;

                    public sealed class C : IDisposable
                    {
                        private Bar bar = new Bar(Stream.Null);

                        public void Set(Stream stream)
                        {
                            ↓this.bar = stream;
                        }

                        public void Dispose()
                        {
                            this.bar.Dispose();
                        }
                    }
                }
                """;

            var after = """
                namespace N
                {
                    using System;
                    using System.IO;

                    public sealed class C : IDisposable
                    {
                        private Bar bar = new Bar(Stream.Null);

                        public void Set(Stream stream)
                        {
                            this.bar?.Dispose();
                            this.bar = stream;
                        }

                        public void Dispose()
                        {
                            this.bar.Dispose();
                        }
                    }
                }
                """;

            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, new[] { Bar, before }, after);
        }
    }
}
