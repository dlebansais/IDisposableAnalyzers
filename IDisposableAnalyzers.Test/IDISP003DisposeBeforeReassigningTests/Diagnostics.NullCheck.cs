namespace IDisposableAnalyzers.Test.IDISP003DisposeBeforeReassigningTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    private const string NullCheckCode = """
        namespace N;

        using System;
        using System.Collections.Generic;
        using System.IO;

        public sealed class C : IDisposable
        {
            private Stream? stream;

            public Stream? M(string path, bool b, int n, IEnumerable<string> paths, C other)
            {
                if (n > 5)
                {
                    STATEMENTS
                }

                return this.stream;
            }

            public void Reset()
            {
                this.stream?.Dispose();
                this.stream = null;
            }

            public void Dispose() => this.stream?.Dispose();

            private static Stream? Open(int n) => n == 3 ? File.OpenRead("x") : null;

            private static void Create(out Stream? x) => x = File.OpenRead("x");
        }
        """;

    // The condition does not say that the member is null in the branch of the assignment.
    [TestCase("if (this.stream is null) { n++; } else { ↓this.stream = File.OpenRead(path); }")]
    [TestCase("if (this.stream != null) { ↓this.stream = File.OpenRead(path); }")]
    [TestCase("if (this.stream != null) { if (b) { ↓this.stream = File.OpenRead(path); } }")]
    [TestCase("if (this.stream != null && b) { n++; } else { ↓this.stream = File.OpenRead(path); }")]
    [TestCase("if (this.stream is null || b) { if (n > 1) { ↓this.stream = File.OpenRead(path); } }")]
    [TestCase("if (!(this.stream is null && b)) { ↓this.stream = File.OpenRead(path); }")]
    [TestCase("if (this.stream is { Length: 1 }) { n++; } else { ↓this.stream = File.OpenRead(path); }")]
    [TestCase("if (other.stream is null) { if (b) { ↓this.stream = File.OpenRead(path); } }")]
    [TestCase("if (this.stream is null) { if (b) { ↓other.stream = File.OpenRead(path); } }")]
    [TestCase("↓this.stream = this.stream is null ? this.stream : File.OpenRead(path);")]
    [TestCase("↓this.stream = this.stream is null ? File.OpenRead(path) : File.OpenWrite(path);")]
    [TestCase("↓this.stream = this.stream is null || b ? File.OpenRead(path) : this.stream;")]
    public static void NotNullChecked(string statements)
    {
        var code = NullCheckCode.AssertReplace("STATEMENTS", statements);

        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
    }

    // The member gets a value between the check and the assignment.
    [TestCase("if (this.stream is null) { this.stream = File.OpenRead(path); if (b) { ↓this.stream = File.OpenRead(path); } }")]
    [TestCase("if (this.stream is null) { if (b) { this.stream = File.OpenRead(path); } if (n > 1) { ↓this.stream = File.OpenRead(path); } }")]
    [TestCase("if (this.stream is null) { Create(out this.stream); if (b) { ↓this.stream = File.OpenRead(path); } }")]
    [TestCase("if (this.stream is null) { (this.stream, n) = (File.OpenRead(path), 1); if (b) { ↓this.stream = File.OpenRead(path); } }")]
    [TestCase("if (this.stream is null) { try { if (b) { this.stream = File.OpenRead(path); throw new Exception(); } } catch (Exception) { if (n > 1) { ↓this.stream = File.OpenRead(path); } } }")]
    [TestCase("if (this.stream is null) { foreach (var x in paths) { if (b) { ↓this.stream = File.OpenRead(x); } } }")]
    [TestCase("if (this.stream is null) { while (n-- > 0) { if (b) { ↓this.stream = File.OpenRead(path); } } }")]
    [TestCase("if (this.stream != null) { n++; } else { foreach (var x in paths) { ↓this.stream = File.OpenRead(x); } }")]
    [TestCase("if (this.stream != null) { return null; } if (b) { this.stream = File.OpenRead(path); } ↓this.stream = File.OpenRead(path);")]
    [TestCase("if (this.stream is null) { Action a = () => { if (b) { ↓this.stream = File.OpenRead(path); } }; a(); a(); }")]
    public static void AssignedAfterNullCheck(string statements)
    {
        var code = NullCheckCode.AssertReplace("STATEMENTS", statements);

        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
    }

    [TestCase("while (this.stream is not null) { ↓this.stream = Open(n); }")]
    [TestCase("while (this.stream is null || b) { ↓this.stream = Open(n); }")]
    [TestCase("while (this.stream is null) { this.stream = File.OpenRead(path); ↓this.stream = File.OpenRead(path); }")]
    [TestCase("while (this.stream is null) { foreach (var x in paths) { ↓this.stream = File.OpenRead(x); } }")]
    [TestCase("do { ↓this.stream = Open(n); } while (this.stream is null);")]
    [TestCase("var c = Open(n); do { ↓c = Open(n); } while (c is null); return c;")]
    [TestCase("Stream? c; Create(out c); do { ↓c = Open(n); } while (c is null); return c;")]
    [TestCase("Stream? c = null; if (b) { c = File.OpenRead(path); } do { ↓c = Open(n); } while (c is null); return c;")]
    [TestCase("Stream? c = null; foreach (var x in paths) { do { ↓c = Open(n); } while (c is null); } return c;")]
    [TestCase("Stream? c = null; do { ↓c = Open(n); } while (c is not null); return c;")]
    public static void NotNullCheckedInLoopCondition(string statements)
    {
        var code = NullCheckCode.AssertReplace("STATEMENTS", statements);

        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
    }

    // A method of the type that is called between the check and the assignment creates the value.
    [TestCase("if (this.stream is null) { this.Init(path); if (b) { ↓this.stream = File.OpenRead(path); } }")]
    [TestCase("if (this.stream is null) { Init(path); if (b) { ↓this.stream = File.OpenRead(path); } }")]
    [TestCase("if (this.stream is null) { this.Nested(path); if (b) { ↓this.stream = File.OpenRead(path); } }")]
    [TestCase("if (this.stream is null) { if (n > 6) { this.Init(path); } if (b) { ↓this.stream = File.OpenRead(path); } }")]
    [TestCase("if (this.stream != null) { n++; } else { this.Init(path); ↓this.stream = File.OpenRead(path); }")]
    public static void AssignedInMethodAfterNullCheck(string statements)
    {
        var code = NullCheckCode.AssertReplace("STATEMENTS", statements)
                                .AssertReplace("private static Stream? Open(int n)", "private void Nested(string path) => this.Init(path);\n\n    private void Init(string path) { if (this.stream is null) { this.stream = File.OpenRead(path); } }\n\n    private static Stream? Open(int n)");

        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
    }

    [TestCase("if (this.stream is null) { switch (n) { case 6: this.stream = File.OpenRead(path); goto case 7; case 7: ↓this.stream = File.OpenRead(path); break; } }")]
    [TestCase("if (this.stream is null) { switch (n) { case 6: this.stream = File.OpenRead(path); goto default; default: ↓this.stream = File.OpenRead(path); break; } }")]
    [TestCase("if (this.stream is null) { switch (n) { case 6: this.stream = File.OpenRead(path); goto case 7; case 7: n++; goto case 8; case 8: ↓this.stream = File.OpenRead(path); break; } }")]
    [TestCase("if (this.stream is null) { switch (n) { case 6: if (b) { this.stream = File.OpenRead(path); } goto case 7; case 7: ↓this.stream = File.OpenRead(path); break; } }")]
    public static void AssignedInSectionThatJumpsToOther(string statements)
    {
        var code = NullCheckCode.AssertReplace("STATEMENTS", statements);

        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
    }
}
