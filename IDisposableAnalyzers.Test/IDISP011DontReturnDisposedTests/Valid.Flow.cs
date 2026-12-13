namespace IDisposableAnalyzers.Test.IDISP011DontReturnDisposedTests;

using Gu.Roslyn.Asserts;
using Microsoft.CodeAnalysis;
using NUnit.Framework;

internal static partial class Valid
{
    internal static class Flow
    {
        private static readonly ReturnValueAnalyzer Analyzer = new();
        private static readonly DiagnosticDescriptor Descriptor = Descriptors.IDISP011DontReturnDisposed;

        [TestCase("if (flag) { stream.Dispose(); return null; } if (other) { return stream; } stream.Dispose(); return null;")]
        [TestCase("if (flag) { stream.Dispose(); throw new System.Exception(); } if (other) { return stream; } stream.Dispose(); return null;")]
        [TestCase("if (flag) { stream.Dispose(); return null; } else if (other) { return stream; } stream.Dispose(); return null;")]
        [TestCase("if (flag) { if (other) { stream.Dispose(); } return null; } if (other) { return stream; } return stream;")]
        [TestCase("if (flag) { using (File.OpenRead(fileName)) { stream.Dispose(); } return null; } return stream;")]
        [TestCase("if (flag) { foreach (var c in fileName) { if (c == 'a') { break; } stream.Dispose(); } return null; } if (other) { return stream; } return null;")]
        [TestCase("switch (fileName) { case \"a\": stream.Dispose(); return null; } if (other) { return stream; } return null;")]
        [TestCase("try { if (flag) { stream.Dispose(); throw new System.Exception(); } if (other) { return stream; } } finally { System.Console.WriteLine(); } return null;")]
        [TestCase("try { stream.ReadByte(); } catch (IOException) { if (flag) { stream.Dispose(); return null; } if (other) { return stream; } } return null;")]
        [TestCase("while (true) { if (flag) { return stream; } if (other) { stream.Dispose(); return null; } }")]
        public static void DisposedInSiblingBranchThatExits(string statements)
        {
            var code = """
                namespace N
                {
                    using System.IO;

                    public sealed class C
                    {
                        public static FileStream? M(string fileName, bool flag, bool other)
                        {
                            FileStream? stream = File.OpenRead(fileName);
                            STATEMENTS
                        }
                    }
                }
                """.AssertReplace("STATEMENTS", statements);

            RoslynAssert.Valid(Analyzer, Descriptor, code);
        }

        [TestCase("foreach (var c in fileName) { var s = File.OpenRead(fileName); if (flag) { s.Dispose(); continue; } if (other) { return s; } s.Dispose(); } return null;")]
        [TestCase("foreach (var c in fileName) { var s = File.OpenRead(fileName); if (flag) { s.Dispose(); break; } if (other) { return s; } s.Dispose(); } return null;")]
        [TestCase("foreach (var c in fileName) { if (flag) { stream.Dispose(); break; } if (other) { return stream; } } return null;")]
        public static void DisposedInBranchThatLeavesTheLoop(string statements)
        {
            var code = """
                namespace N
                {
                    using System.IO;

                    public sealed class C
                    {
                        public static FileStream? M(string fileName, bool flag, bool other)
                        {
                            FileStream? stream = File.OpenRead(fileName);
                            STATEMENTS
                        }
                    }
                }
                """.AssertReplace("STATEMENTS", statements);

            RoslynAssert.Valid(Analyzer, Descriptor, code);
        }

        [TestCase("if (flag) { stream.Dispose(); stream = null; } return stream;")]
        [TestCase("if (flag) { stream?.Dispose(); stream = null; } if (other) { return stream; } return null;")]
        [TestCase("stream = null; try { stream = File.OpenRead(fileName); stream.ReadByte(); } catch (IOException) { stream?.Dispose(); stream = null; } return stream;")]
        [TestCase("if (flag) { if (stream != null) { stream.Dispose(); } stream = null; } return stream;")]
        [TestCase("if (flag) { try { stream.Dispose(); } finally { System.Console.WriteLine(); } stream = null; } return stream;")]
        [TestCase("foreach (var c in fileName) { if (flag) { return stream; } stream?.Dispose(); stream = null; } return null;")]
        [TestCase("if (flag) { System.Threading.Interlocked.Exchange(ref stream, null)?.Dispose(); } return stream;")]
        public static void SetToNullAfterDispose(string statements)
        {
            var code = """
                namespace N
                {
                    using System.IO;

                    public sealed class C
                    {
                        public static FileStream? M(string fileName, bool flag, bool other)
                        {
                            FileStream? stream = File.OpenRead(fileName);
                            STATEMENTS
                        }
                    }
                }
                """.AssertReplace("STATEMENTS", statements);

            RoslynAssert.Valid(Analyzer, Descriptor, code);
        }

        [TestCase("FileStream? second = File.OpenRead(fileName); if (flag) { stream.Dispose(); stream = second; } return stream;")]
        public static void ReplacedByAnotherValueAfterDispose(string statements)
        {
            var code = """
                namespace N
                {
                    using System.IO;

                    public sealed class C
                    {
                        public static FileStream? M(string fileName, bool flag, bool other)
                        {
                            FileStream? stream = File.OpenRead(fileName);
                            STATEMENTS
                        }
                    }
                }
                """.AssertReplace("STATEMENTS", statements);

            RoslynAssert.Valid(Analyzer, Descriptor, code);
        }
    }
}
