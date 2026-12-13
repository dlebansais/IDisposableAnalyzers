namespace IDisposableAnalyzers.Test.IDISP003DisposeBeforeReassigningTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid<T>
{
    [TestCase("try { if (flag) { stream.Dispose(); return; } stream.Dispose(); } finally { stream = null; }")]
    [TestCase("foreach (var c in fileName) { try { stream?.Dispose(); continue; } finally { stream = null; } }")]
    [TestCase("if (flag) { stream.Dispose(); } else { stream.Dispose(); } stream = File.OpenRead(fileName);")]
    [TestCase("foreach (var c in fileName) { stream?.Dispose(); if (flag) { stream = File.OpenRead(fileName); stream.Dispose(); } stream = File.OpenRead(fileName); }")]
    [TestCase("if (flag) { stream.Dispose(); stream = null; } else { stream.Dispose(); } stream = File.OpenRead(fileName);")]
    public static void AssignedWhereTheDisposedValueIsStillHeld(string statements)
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

        RoslynAssert.Valid(Analyzer, code);
    }

    [TestCase("stream.Dispose(); stream = null; if (flag) { stream = File.OpenRead(fileName); stream.Dispose(); return; } if (other) { stream = File.OpenRead(fileName); }")]
    [TestCase("stream.Dispose(); while (other) { stream = File.OpenRead(fileName); stream.Dispose(); return; }")]
    public static void AssignedInBranchThatExits(string statements)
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

        RoslynAssert.Valid(Analyzer, code);
    }
}
