namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using Microsoft.CodeAnalysis.Diagnostics;
using NUnit.Framework;

internal static partial class CodeFix
{
    internal static class HandedOff
    {
        private static readonly DiagnosticAnalyzer ArgumentAnalyzer = new ArgumentAnalyzer();
        private static readonly DiagnosticAnalyzer AssignmentAnalyzer = new AssignmentAnalyzer();
        private static readonly DiagnosticAnalyzer LocalDeclarationAnalyzer = new LocalDeclarationAnalyzer();
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP001DisposeCreated);
        private static readonly AddUsingFix Fix = new();

        [Test]
        public static void NoFixWhenReturnedInIf()
        {
            var code = """
                namespace N
                {
                    using System.IO;

                    public sealed class C
                    {
                        public static Stream? M(string path)
                        {
                            ↓FileStream stream = File.OpenRead(path);
                            if (stream.Length > 0)
                            {
                                return stream;
                            }

                            return null;
                        }
                    }
                }
                """;

            RoslynAssert.NoFix(LocalDeclarationAnalyzer, Fix, ExpectedDiagnostic, code);
        }

        [TestCase("return stream;")]
        [TestCase("return (Stream)stream;")]
        [TestCase("result = stream;")]
        [TestCase("return new BufferedStream(stream);")]
        [TestCase("var reader = new BufferedStream(stream); return reader;")]
        [TestCase("this.streams.Add(stream);")]
        [TestCase("this.member = stream;")]
        [TestCase("this.member = new BufferedStream(stream);")]
        [TestCase("last = stream;")]
        [TestCase("last = new BufferedStream(stream);")]
        [TestCase("Stream copy; copy = stream; return copy;")]
        [TestCase("if (stream is FileStream file) { return file; }")]
        [TestCase("this.Keep(stream);")]
        [TestCase("this.read = () => stream.ReadByte();")]
        public static void NoFixWhenHandedOffInIf(string statement)
        {
            var code = """
                namespace N
                {
                    using System;
                    using System.Collections.Generic;
                    using System.IO;

                    public sealed class C
                    {
                        private readonly List<Stream> streams = new();
                        private Stream? member;
                        private Func<int> read = () => 0;

                        public Stream? M(string path, out Stream? result)
                        {
                            result = null;
                            Stream? last = null;
                            ↓var stream = File.OpenRead(path);
                            if (stream.Length > 0)
                            {
                                path.ToString();
                            }

                            Console.WriteLine(this.member?.Length + this.streams.Count + this.read());
                            return last;
                        }

                        private void Keep(Stream stream)
                        {
                            this.member = stream;
                        }
                    }
                }
                """.AssertReplace("path.ToString();", statement);

            RoslynAssert.NoFix(LocalDeclarationAnalyzer, Fix, ExpectedDiagnostic, code);
        }

        [TestCase("return new StreamReader(stream, leaveOpen: true);")]
        [TestCase("return (stream, 1);")]
        [TestCase("return new Holder(stream);")]
        [TestCase("return new { stream };")]
        [TestCase("var holder = new Holder(stream); return holder;")]
        [TestCase("System.Func<int> read = () => stream.ReadByte(); return read;")]
        public static void NoFixWhenReturnedInObject(string statement)
        {
            var code = """
                namespace N
                {
                    using System.IO;

                    public sealed class C
                    {
                        public static object? M(string path)
                        {
                            ↓var stream = File.OpenRead(path);
                            if (stream.Length > 0)
                            {
                                path.ToString();
                            }

                            return null;
                        }

                        private sealed class Holder
                        {
                            private readonly Stream stream;

                            public Holder(Stream stream)
                            {
                                this.stream = stream;
                            }

                            public long Length => this.stream.Length;
                        }
                    }
                }
                """.AssertReplace("path.ToString();", statement);

            RoslynAssert.NoFix(LocalDeclarationAnalyzer, Fix, ExpectedDiagnostic, code);
        }

        [TestCase("Console.WriteLine(stream.Length);")]
        [TestCase("return stream.Length;")]
        [TestCase("using var reader = new StreamReader(stream); return reader.Read();")]
        [TestCase("return new StreamReader(stream).Read();")]
        [TestCase("Stream copy; copy = stream; return copy.ReadByte();")]
        [TestCase("last = stream.ReadByte();")]
        [TestCase("Print(stream);")]
        [TestCase("Action print = () => Console.WriteLine(stream.Length); print();")]
        [TestCase("return new Size(stream);")]
        public static void UsedInIf(string statement)
        {
            var before = """
                namespace N
                {
                    using System;
                    using System.IO;

                    public sealed class C
                    {
                        public static object? M(string path)
                        {
                            var last = 0;
                            ↓var stream = File.OpenRead(path);
                            if (stream.Length > 0)
                            {
                                path.ToString();
                            }

                            return last;
                        }

                        private static void Print(Stream stream)
                        {
                            Console.WriteLine(stream.Length);
                        }

                        private sealed class Size
                        {
                            public Size(Stream stream)
                            {
                                this.Length = stream.Length;
                            }

                            public long Length { get; }
                        }
                    }
                }
                """.AssertReplace("path.ToString();", statement);

            var after = before.AssertReplace("↓var stream", "using var stream");
            RoslynAssert.CodeFix(LocalDeclarationAnalyzer, Fix, ExpectedDiagnostic, before, after, fixTitle: "using");
        }

        [Test]
        public static void NoFixWhenAssignedAndReturnedInIf()
        {
            var code = """
                namespace N
                {
                    using System.IO;

                    public sealed class C
                    {
                        public static Stream? M(string path)
                        {
                            Stream stream;
                            ↓stream = File.OpenRead(path);
                            if (stream.Length > 0)
                            {
                                return stream;
                            }

                            return null;
                        }
                    }
                }
                """;

            RoslynAssert.NoFix(AssignmentAnalyzer, Fix, ExpectedDiagnostic, code);
        }

        [Test]
        public static void NoFixWhenOutLocalIsReturnedInNestedIf()
        {
            var code = """
                namespace N
                {
                    using System.IO;

                    public sealed class C
                    {
                        public static Stream? M(string path)
                        {
                            if (TryOpen(path, ↓out var stream))
                            {
                                if (stream.Length > 0)
                                {
                                    return stream;
                                }
                            }

                            return null;
                        }

                        private static bool TryOpen(string path, out Stream stream)
                        {
                            stream = File.OpenRead(path);
                            return true;
                        }
                    }
                }
                """;

            RoslynAssert.NoFix(ArgumentAnalyzer, Fix, ExpectedDiagnostic, code);
        }

        [Test]
        public static void NoFixWhenOutLocalIsStoredInNestedIf()
        {
            var code = """
                namespace N
                {
                    using System.Collections.Generic;
                    using System.IO;

                    public sealed class C
                    {
                        private static readonly List<Stream> Streams = new();

                        public static void M(string path)
                        {
                            if (TryOpen(path, ↓out var stream))
                            {
                                if (stream.Length > 0)
                                {
                                    Streams.Add(stream);
                                }
                            }
                        }

                        private static bool TryOpen(string path, out Stream stream)
                        {
                            stream = File.OpenRead(path);
                            return true;
                        }
                    }
                }
                """;

            RoslynAssert.NoFix(ArgumentAnalyzer, Fix, ExpectedDiagnostic, code);
        }
    }
}
