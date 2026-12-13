namespace IDisposableAnalyzers.Test.IDISP011DontReturnDisposedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    internal static class Flow
    {
        private static readonly ReturnValueAnalyzer Analyzer = new();
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP011DontReturnDisposed);

        [TestCase("if (flag) { stream.Dispose(); } if (other) { return ↓stream; } return null;")]
        [TestCase("if (flag) { stream.Dispose(); if (other) { return null; } } if (other) { return ↓stream; } return null;")]
        [TestCase("if (flag) { if (other) { stream.Dispose(); } } if (other) { return ↓stream; } return null;")]
        [TestCase("foreach (var c in fileName) { if (flag) { stream.Dispose(); if (other) { break; } return null; } } if (other) { return ↓stream; } return null;")]
        [TestCase("foreach (var c in fileName) { if (flag) { if (other) { stream.Dispose(); break; } return null; } } if (other) { return ↓stream; } return null;")]
        [TestCase("switch (fileName) { case \"a\": stream.Dispose(); if (flag) { break; } return null; } if (other) { return ↓stream; } return null;")]
        [TestCase("try { if (flag) { stream.Dispose(); throw new IOException(); } } catch (IOException) { System.Console.WriteLine(); } if (other) { return ↓stream; } return null;")]
        [TestCase("if (flag) { { stream.Dispose(); } if (other) { goto end; } return null; } end: if (other) { return ↓stream; } return null;")]
        public static void DisposedInSiblingBranch(string statements)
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

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }

        [TestCase("foreach (var c in fileName) { if (flag) { stream.Dispose(); continue; } if (other) { return ↓stream; } } return null;")]
        [TestCase("foreach (var a in fileName) { foreach (var b in fileName) { if (flag) { stream.Dispose(); break; } if (other) { return ↓stream; } } } return null;")]
        [TestCase("while (true) { if (flag) { return ↓stream; } if (other) { stream.Dispose(); } }")]
        [TestCase("while (true) { try { if (flag) { stream.Dispose(); throw new IOException(); } if (other) { return ↓stream; } } catch (IOException) { System.Console.WriteLine(); } }")]
        [TestCase("for (var s = File.OpenRead(fileName); ;) { if (flag) { s.Dispose(); continue; } if (other) { return ↓s; } }")]
        [TestCase("while (true) { while (true) { if (flag) { return ↓stream; } stream.Dispose(); if (other) { break; } } return null; }")]
        public static void DisposedInBranchOfPreviousIteration(string statements)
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

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }

        [TestCase("stream.Dispose(); if (flag) { stream = null; } return ↓stream;")]
        [TestCase("if (flag) { stream.Dispose(); if (other) { stream = null; } } return ↓stream;")]
        [TestCase("if (flag) { stream = null; } else { stream.Dispose(); } return ↓stream;")]
        [TestCase("foreach (var c in fileName) { stream?.Dispose(); if (flag) { return ↓stream; } stream = null; } return null;")]
        [TestCase("foreach (var c in fileName) { if (flag) { stream?.Dispose(); if (other) { break; } } stream = null; } return ↓stream;")]
        [TestCase("if (flag) { FileStream? second = stream; stream.Dispose(); second = null; } return ↓stream;")]
        public static void NotAlwaysSetToNullAfterDispose(string statements)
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

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }
    }
}
