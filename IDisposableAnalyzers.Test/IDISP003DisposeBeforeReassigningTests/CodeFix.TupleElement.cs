namespace IDisposableAnalyzers.Test.IDISP003DisposeBeforeReassigningTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class CodeFix
{
    internal static class TupleElement
    {
        [TestCase("var pair = (File.OpenRead(file), File.OpenRead(file));", "pair.Item1")]
        [TestCase("var pair = (File.OpenRead(file), 1);", "pair.Item1")]
        [TestCase("(Stream, Stream) pair = (File.OpenRead(file), File.OpenRead(file));", "pair.Item1")]
        [TestCase("var pair = (Reader: File.OpenRead(file), Writer: File.OpenRead(file));", "pair.Reader")]
        [TestCase("(Stream Reader, Stream Writer) pair = (File.OpenRead(file), File.OpenRead(file));", "pair.Reader")]
        [TestCase("var pair = Create(file);", "pair.Item1")]
        public static void LocalElementReassigned(string declaration, string element)
        {
            var before = """
                namespace N
                {
                    using System.IO;

                    public static class C
                    {
                        public static void M(string file)
                        {
                            var pair = (File.OpenRead(file), File.OpenRead(file));
                            ↓pair.Item1 = File.OpenRead(file);
                            pair.Item1.Dispose();
                        }

                        private static (Stream, Stream) Create(string file) => (File.OpenRead(file), File.OpenRead(file));
                    }
                }
                """.AssertReplace("var pair = (File.OpenRead(file), File.OpenRead(file));", declaration)
                   .AssertReplace("pair.Item1", element);

            var after = """
                namespace N
                {
                    using System.IO;

                    public static class C
                    {
                        public static void M(string file)
                        {
                            var pair = (File.OpenRead(file), File.OpenRead(file));
                            pair.Item1?.Dispose();
                            pair.Item1 = File.OpenRead(file);
                            pair.Item1.Dispose();
                        }

                        private static (Stream, Stream) Create(string file) => (File.OpenRead(file), File.OpenRead(file));
                    }
                }
                """.AssertReplace("var pair = (File.OpenRead(file), File.OpenRead(file));", declaration)
                   .AssertReplace("pair.Item1", element);

            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
        }

        [Test]
        public static void SecondElementReassigned()
        {
            var before = """
                namespace N
                {
                    using System.IO;

                    public static class C
                    {
                        public static void M(string file)
                        {
                            var pair = (1, File.OpenRead(file));
                            ↓pair.Item2 = File.OpenRead(file);
                            pair.Item2.Dispose();
                        }
                    }
                }
                """;

            var after = """
                namespace N
                {
                    using System.IO;

                    public static class C
                    {
                        public static void M(string file)
                        {
                            var pair = (1, File.OpenRead(file));
                            pair.Item2?.Dispose();
                            pair.Item2 = File.OpenRead(file);
                            pair.Item2.Dispose();
                        }
                    }
                }
                """;

            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
        }

        [Test]
        public static void ObjectElementReassigned()
        {
            var before = """
                namespace N
                {
                    using System.IO;

                    public static class C
                    {
                        public static void M(string file)
                        {
                            (object, int) pair = (File.OpenRead(file), 1);
                            ↓pair.Item1 = File.OpenRead(file);
                        }
                    }
                }
                """;

            var after = """
                namespace N
                {
                    using System.IO;

                    public static class C
                    {
                        public static void M(string file)
                        {
                            (object, int) pair = (File.OpenRead(file), 1);
                            (pair.Item1 as System.IDisposable)?.Dispose();
                            pair.Item1 = File.OpenRead(file);
                        }
                    }
                }
                """;

            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
        }

        [TestCase("private (Stream, Stream) pair = (File.OpenRead(string.Empty), File.OpenRead(string.Empty));", "this.pair.Item1")]
        [TestCase("private (Stream Reader, Stream Writer) pair = (File.OpenRead(string.Empty), File.OpenRead(string.Empty));", "this.pair.Reader")]
        [TestCase("private (Stream, Stream) pair = Create();", "this.pair.Item1")]
        [TestCase("private (Stream, Stream) pair = (File.OpenRead(string.Empty), File.OpenRead(string.Empty));", "pair.Item1")]
        public static void MemberElementReassigned(string declaration, string element)
        {
            var before = """
                namespace N
                {
                    using System;
                    using System.IO;

                    public sealed class C : IDisposable
                    {
                        private (Stream, Stream) pair = (File.OpenRead(string.Empty), File.OpenRead(string.Empty));

                        public void M(string file)
                        {
                            ↓this.pair.Item1 = File.OpenRead(file);
                        }

                        public void Dispose()
                        {
                        }

                        private static (Stream, Stream) Create() => (File.OpenRead(string.Empty), File.OpenRead(string.Empty));
                    }
                }
                """.AssertReplace("private (Stream, Stream) pair = (File.OpenRead(string.Empty), File.OpenRead(string.Empty));", declaration)
                   .AssertReplace("this.pair.Item1", element);

            var after = """
                namespace N
                {
                    using System;
                    using System.IO;

                    public sealed class C : IDisposable
                    {
                        private (Stream, Stream) pair = (File.OpenRead(string.Empty), File.OpenRead(string.Empty));

                        public void M(string file)
                        {
                            this.pair.Item1?.Dispose();
                            this.pair.Item1 = File.OpenRead(file);
                        }

                        public void Dispose()
                        {
                        }

                        private static (Stream, Stream) Create() => (File.OpenRead(string.Empty), File.OpenRead(string.Empty));
                    }
                }
                """.AssertReplace("private (Stream, Stream) pair = (File.OpenRead(string.Empty), File.OpenRead(string.Empty));", declaration)
                   .AssertReplace("this.pair.Item1", element);

            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
        }

        [Test]
        public static void ElementReassignedAfterGuard()
        {
            var before = """
                namespace N
                {
                    using System.IO;

                    public static class C
                    {
                        public static void M(string file, bool condition)
                        {
                            var pair = (File.OpenRead(file), 1);
                            if (condition)
                                ↓pair.Item1 = File.OpenRead(file);
                            pair.Item1.Dispose();
                        }
                    }
                }
                """;

            var after = """
                namespace N
                {
                    using System.IO;

                    public static class C
                    {
                        public static void M(string file, bool condition)
                        {
                            var pair = (File.OpenRead(file), 1);
                            if (condition)
                            {
                                pair.Item1?.Dispose();
                                pair.Item1 = File.OpenRead(file);
                            }

                            pair.Item1.Dispose();
                        }
                    }
                }
                """;

            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
        }

        [Test]
        public static void ElementAssignedTwice()
        {
            var before = """
                namespace N
                {
                    using System.IO;

                    public static class C
                    {
                        public static void M(string file)
                        {
                            (Stream?, int) pair = (null, 1);
                            pair.Item1 = File.OpenRead(file);
                            ↓pair.Item1 = File.OpenRead(file);
                            pair.Item1.Dispose();
                        }
                    }
                }
                """;

            var after = """
                namespace N
                {
                    using System.IO;

                    public static class C
                    {
                        public static void M(string file)
                        {
                            (Stream?, int) pair = (null, 1);
                            pair.Item1 = File.OpenRead(file);
                            pair.Item1?.Dispose();
                            pair.Item1 = File.OpenRead(file);
                            pair.Item1.Dispose();
                        }
                    }
                }
                """;

            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
        }

        [Test]
        public static void ElementDisposedThenAssignedTwice()
        {
            var before = """
                namespace N
                {
                    using System.IO;

                    public static class C
                    {
                        public static void M(string file)
                        {
                            var pair = (File.OpenRead(file), 1);
                            pair.Item1.Dispose();
                            pair.Item1 = File.OpenRead(file);
                            ↓pair.Item1 = File.OpenRead(file);
                            pair.Item1.Dispose();
                        }
                    }
                }
                """;

            var after = """
                namespace N
                {
                    using System.IO;

                    public static class C
                    {
                        public static void M(string file)
                        {
                            var pair = (File.OpenRead(file), 1);
                            pair.Item1.Dispose();
                            pair.Item1 = File.OpenRead(file);
                            pair.Item1?.Dispose();
                            pair.Item1 = File.OpenRead(file);
                            pair.Item1.Dispose();
                        }
                    }
                }
                """;

            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
        }

        [Test]
        public static void MemberElementInitializedThenAssignedInConstructor()
        {
            var before = """
                namespace N
                {
                    using System.IO;

                    public class C
                    {
                        private (Stream, int) pair = (File.OpenRead(string.Empty), 1);

                        public C(string file)
                        {
                            ↓this.pair.Item1 = File.OpenRead(file);
                        }

                        public int M() => this.pair.Item2;
                    }
                }
                """;

            var after = """
                namespace N
                {
                    using System.IO;

                    public class C
                    {
                        private (Stream, int) pair = (File.OpenRead(string.Empty), 1);

                        public C(string file)
                        {
                            this.pair.Item1?.Dispose();
                            this.pair.Item1 = File.OpenRead(file);
                        }

                        public int M() => this.pair.Item2;
                    }
                }
                """;

            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
        }

        [Test]
        public static void NoFixForAsyncOnlyElement()
        {
            var asyncOnly = """
                namespace N
                {
                    using System;
                    using System.Threading.Tasks;

                    public sealed class AsyncOnly : IAsyncDisposable
                    {
                        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
                    }
                }
                """;

            var code = """
                namespace N
                {
                    public static class C
                    {
                        public static void M()
                        {
                            var pair = (new AsyncOnly(), 1);
                            ↓pair.Item1 = new AsyncOnly();
                        }
                    }
                }
                """;

            RoslynAssert.NoFix(Analyzer, Fix, ExpectedDiagnostic, [asyncOnly, code]);
        }
    }
}
