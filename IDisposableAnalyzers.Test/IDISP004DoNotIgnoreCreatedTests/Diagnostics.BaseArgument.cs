namespace IDisposableAnalyzers.Test.IDISP004DoNotIgnoreCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    internal static class BaseArgument
    {
        private static readonly CreationAnalyzer Analyzer = new();
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP004DoNotIgnoreCreated);

        [Test]
        public static void PrimaryConstructorBaseDoesNotOwnArgument()
        {
            var code = """
                namespace N
                {
                    using System.IO;

                    public class B(Stream stream)
                    {
                        public int Read() => stream.ReadByte();
                    }

                    public class C(string fileName) : B(↓File.OpenRead(fileName))
                    {
                    }
                }
                """;
            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }

        [Test]
        public static void ConstructorInitializerBaseDoesNotOwnArgument()
        {
            var code = """
                namespace N
                {
                    using System.IO;

                    public class B
                    {
                        private readonly Stream stream;

                        public B(Stream stream)
                        {
                            this.stream = stream;
                        }

                        public int Read() => this.stream.ReadByte();
                    }

                    public class C : B
                    {
                        public C(string fileName)
                            : base(↓File.OpenRead(fileName))
                        {
                        }
                    }
                }
                """;
            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }

        [Test]
        public static void ConstructorInitializerThisDoesNotOwnArgument()
        {
            var code = """
                namespace N
                {
                    using System.IO;

                    public sealed class C
                    {
                        private readonly int first;

                        public C(string fileName)
                            : this(↓File.OpenRead(fileName))
                        {
                        }

                        private C(Stream stream)
                        {
                            this.first = stream.ReadByte();
                        }

                        public int First => this.first;
                    }
                }
                """;
            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }

        [Test]
        public static void ConstructorInitializerStreamReaderLeaveOpen()
        {
            var code = """
                namespace N
                {
                    using System.IO;

                    public class C : StreamReader
                    {
                        public C(string fileName)
                            : base(↓File.OpenRead(fileName), leaveOpen: true)
                        {
                        }
                    }
                }
                """;
            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }

        [Test]
        public static void PrimaryConstructorStreamReaderLeaveOpen()
        {
            var code = """
                namespace N
                {
                    using System.IO;

                    public class C(string fileName) : StreamReader(↓File.OpenRead(fileName), leaveOpen: true)
                    {
                    }
                }
                """;
            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }
    }
}
