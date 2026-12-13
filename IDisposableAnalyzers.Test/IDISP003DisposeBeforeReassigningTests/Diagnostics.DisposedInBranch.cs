namespace IDisposableAnalyzers.Test.IDISP003DisposeBeforeReassigningTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    [TestCase("if (flag) { stream.Dispose(); return; } if (other) { ↓stream = File.OpenRead(fileName); }")]
    [TestCase("if (flag) { stream.Dispose(); throw new IOException(); } if (other) { ↓stream = File.OpenRead(fileName); }")]
    public static void DisposedInSiblingBranchThatExits(string statements)
    {
        var code = """
            namespace N
            {
                using System.IO;

                public sealed class C
                {
                    public static void M(string fileName, bool flag, bool other)
                    {
                        FileStream? stream = File.OpenRead(fileName);
                        STATEMENTS
                        stream?.Dispose();
                    }
                }
            }
            """.AssertReplace("STATEMENTS", statements);

        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
    }

    [TestCase("if (flag) { if (other) { stream.Dispose(); } stream.Dispose(); stream = File.OpenRead(fileName); } ↓stream = File.OpenRead(fileName);")]
    public static void DisposedInNestedBranchThenReassigned(string statements)
    {
        var code = """
            namespace N
            {
                using System.IO;

                public sealed class C
                {
                    public static void M(string fileName, bool flag, bool other)
                    {
                        FileStream? stream = File.OpenRead(fileName);
                        STATEMENTS
                        stream?.Dispose();
                    }
                }
            }
            """.AssertReplace("STATEMENTS", statements);

        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
    }
}
