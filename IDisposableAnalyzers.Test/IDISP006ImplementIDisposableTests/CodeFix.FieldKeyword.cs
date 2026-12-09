namespace IDisposableAnalyzers.Test.IDISP006ImplementIDisposableTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class CodeFix
{
    internal static class FieldKeyword
    {
        private static readonly FieldAndPropertyDeclarationAnalyzer Analyzer = new();

        [TestCase("public Stream Stream { get => field; } = File.OpenRead(string.Empty);")]
        [TestCase("public Stream Stream => field ??= File.OpenRead(string.Empty);")]
        public static void ImplementIDisposableSealedClass(string declaration)
        {
            var before = """
                namespace N
                {
                    using System.IO;

                    public sealed class C
                    {
                        ↓public Stream Stream { get => field; } = File.OpenRead(string.Empty);
                    }
                }
                """.AssertReplace("public Stream Stream { get => field; } = File.OpenRead(string.Empty);", declaration);

            var after = """
                namespace N
                {
                    using System;
                    using System.IO;

                    public sealed class C : IDisposable
                    {
                        private bool disposed;

                        public Stream Stream { get => field; } = File.OpenRead(string.Empty);

                        public void Dispose()
                        {
                            if (this.disposed)
                            {
                                return;
                            }

                            this.disposed = true;
                        }

                        private void ThrowIfDisposed()
                        {
                            if (this.disposed)
                            {
                                throw new ObjectDisposedException(this.GetType().FullName);
                            }
                        }
                    }
                }
                """.AssertReplace("public Stream Stream { get => field; } = File.OpenRead(string.Empty);", declaration);
            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
        }

        [Test]
        public static void PartialPropertyImplementIDisposableSealedClass()
        {
            var before = """
                namespace N
                {
                    using System.IO;

                    public sealed partial class C
                    {
                        public C()
                        {
                            this.Stream = File.OpenRead(string.Empty);
                        }

                        ↓public partial Stream Stream { get; private set; }
                    }

                    public sealed partial class C
                    {
                        public partial Stream Stream { get => field; private set => field = value; }
                    }
                }
                """;
            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, before);
        }
    }
}
