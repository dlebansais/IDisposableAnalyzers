namespace IDisposableAnalyzers.Test.IDISP003DisposeBeforeReassigningTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

// ReSharper disable once UnusedTypeParameter
internal static partial class Valid<T>
{
    private const string EnclosingNullCheckCode = """
        namespace N;

        using System;
        using System.Collections.Generic;
        using System.IO;

        public sealed class C : IDisposable
        {
            private Stream? stream;

            public Stream? M(string path, bool b, int n, IEnumerable<string> paths)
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
        }
        """;

    // The member is null in the branch that runs when it is not different from null.
    [TestCase("if (this.stream != null) { return this.stream; } else { this.stream = File.OpenRead(path); }")]
    [TestCase("if (null != this.stream) { return this.stream; } else this.stream = File.OpenRead(path);")]
    [TestCase("if (this.stream is not null) { n++; } else { this.stream = File.OpenRead(path); }")]
    [TestCase("if (this.stream is { }) { n++; } else { this.stream = File.OpenRead(path); }")]
    [TestCase("if (this.stream is { } x) { return x; } else { this.stream = File.OpenRead(path); }")]
    [TestCase("if (b || this.stream != null) { n++; } else { this.stream = File.OpenRead(path); }")]
    [TestCase("if (!(this.stream is null)) { n++; } else { this.stream = File.OpenRead(path); }")]
    [TestCase("if (this.stream != null) { n++; } else if (b) { this.stream = File.OpenRead(path); } else { this.stream = File.OpenWrite(path); }")]
    [TestCase("if (this.stream != null) { this.stream.Dispose(); this.stream = null; } else { this.stream = File.OpenRead(path); }")]
    public static void WhenElseOfNotNullCheck(string statements)
    {
        var code = EnclosingNullCheckCode.AssertReplace("STATEMENTS", statements);

        RoslynAssert.Valid(Analyzer, code);
    }

    [TestCase("if (this.stream is null) { if (b) { this.stream = File.OpenWrite(path); } else { this.stream = File.OpenRead(path); } }")]
    [TestCase("if (this.stream == null) { if (b) { this.stream = File.OpenRead(path); } }")]
    [TestCase("if (this.stream is null && n > 1) { if (b) { if (n > 2) { this.stream = File.OpenRead(path); } } }")]
    [TestCase("if (this.stream is null) { if (b) { this.stream = File.OpenWrite(path); return this.stream; } this.stream = File.OpenRead(path); }")]
    [TestCase("if (this.stream is null) { if (b) { return this.stream = File.OpenWrite(path); } if (n > 1) { this.stream = File.OpenRead(path); } }")]
    [TestCase("if (this.stream is null) { switch (n) { case 1: this.stream = File.OpenWrite(path); break; default: this.stream = File.OpenRead(path); break; } }")]
    [TestCase("if (this.stream is null) { try { if (b) { this.stream = File.OpenRead(path); } } catch (IOException) { } }")]
    [TestCase("if (this.stream != null) { return this.stream; } if (b) { this.stream = File.OpenWrite(path); } else { this.stream = File.OpenRead(path); }")]
    [TestCase("if (this.stream != null) { return this.stream; } if (b) { this.stream = File.OpenWrite(path); return this.stream; } this.stream = File.OpenRead(path);")]
    public static void WhenNestedInNullCheck(string statements)
    {
        var code = EnclosingNullCheckCode.AssertReplace("STATEMENTS", statements);

        RoslynAssert.Valid(Analyzer, code);
    }

    [TestCase("if (this.stream is not { }) { this.stream = File.OpenRead(path); }")]
    [TestCase("if (!(this.stream is not null)) { this.stream = File.OpenRead(path); }")]
    [TestCase("if (!(this.stream != null || b)) { this.stream = File.OpenRead(path); }")]
    [TestCase("if ((this.stream == null) && (b)) { this.stream = File.OpenRead(path); }")]
    [TestCase("this.stream = this.stream is null ? File.OpenRead(path) : this.stream;")]
    [TestCase("this.stream = this.stream != null ? this.stream : File.OpenRead(path);")]
    [TestCase("this.stream = (this.stream == null && b) ? File.OpenRead(path) : this.stream;")]
    [TestCase("return this.stream is null ? this.stream = File.OpenRead(path) : this.stream;")]
    [TestCase("return this.stream is { } x ? x : this.stream = File.OpenRead(path);")]
    public static void WhenOtherFormOfNullCheck(string statements)
    {
        var code = EnclosingNullCheckCode.AssertReplace("STATEMENTS", statements);

        RoslynAssert.Valid(Analyzer, code);
    }

    // The condition is tested again before each assignment.
    [TestCase("while (this.stream is null) { this.stream = File.OpenRead(path); }")]
    [TestCase("while (this.stream == null && n-- > 0) { System.Threading.Thread.Sleep(1); this.stream = Open(n); }")]
    [TestCase("while (n-- > 0 && this.stream is null) if (b) this.stream = Open(n);")]
    [TestCase("for (var i = 0; i < n && this.stream is null; i++) { this.stream = Open(i); }")]
    [TestCase("for (; this.stream is null;) { try { this.stream = File.OpenRead(path); } catch (IOException) { } }")]
    [TestCase("if (this.stream is null) { do { if (b) { this.stream = Open(n); } } while (this.stream is null && n-- > 0); }")]
    [TestCase("Stream? c = Open(n); while (c is null && n-- > 0) { c = Open(n); } return c;")]
    [TestCase("Stream? c = null; while (c is null) { c = Open(n); } return c;")]
    [TestCase("Stream? c; do { c = Open(n); } while (c is null && n-- > 0); return c;")]
    [TestCase("Stream? c = null; do { c = Open(n); } while (c == null && n-- > 0); return c;")]
    [TestCase("Stream? c = null; do { if (b) { c = Open(n); } else { c = File.OpenRead(path); } } while (c == null && n-- > 0); return c;")]
    [TestCase("Stream? c; c = null; do { c = Open(n); } while (!(c is not null)); return c;")]
    [TestCase("foreach (var x in paths) { Stream? c; do { c = Open(n); } while (c is null); c.Dispose(); }")]
    public static void WhenNullCheckInLoopCondition(string statements)
    {
        var code = EnclosingNullCheckCode.AssertReplace("STATEMENTS", statements);

        RoslynAssert.Valid(Analyzer, code);
    }

    [TestCase("if (this.stream is null) { if (b) { _ = Interlocked.Exchange(ref this.stream, File.OpenRead(path)); } }")]
    [TestCase("if (this.stream != null) { n++; } else { _ = Interlocked.Exchange(ref this.stream, File.OpenRead(path)); }")]
    public static void WhenExchangedInEnclosingNullCheck(string statements)
    {
        var code = EnclosingNullCheckCode.AssertReplace("STATEMENTS", statements)
                                         .AssertReplace("using System.IO;", "using System.IO;\nusing System.Threading;");

        RoslynAssert.Valid(new ArgumentAnalyzer(), code);
    }

    [TestCase("if (this.stream is null) { this.Reset(); if (b) { this.stream = File.OpenRead(path); } }")]
    [TestCase("if (this.stream is null) { _ = Open(n); if (b) { this.stream = File.OpenRead(path); } }")]
    [TestCase("if (this.stream is null) { if (b) { this.Init(path); } else { this.stream = File.OpenRead(path); } }")]
    [TestCase("if (this.stream is null) { if (b) { this.Init(path); return this.stream; } if (n > 6) { this.stream = File.OpenRead(path); } }")]
    [TestCase("if (this.stream is null) { if (b) { this.stream = File.OpenRead(path); } this.Init(path); }")]
    public static void WhenMethodDoesNotAssignBefore(string statements)
    {
        var code = EnclosingNullCheckCode.AssertReplace("STATEMENTS", statements)
                                         .AssertReplace("private static Stream? Open(int n)", "private void Init(string path) { if (this.stream is null) { this.stream = File.OpenRead(path); } }\n\n    private static Stream? Open(int n)");

        RoslynAssert.Valid(Analyzer, code);
    }

    // The section that assigns the member does not jump to the other one.
    [TestCase("if (this.stream is null) { switch (n) { case 6: this.stream = File.OpenRead(path); goto default; case 7: this.stream = File.OpenRead(path); break; default: n++; break; } }")]
    [TestCase("if (this.stream is null) { switch (n) { case 6: n++; goto case 7; case 7: this.stream = File.OpenRead(path); break; } }")]
    [TestCase("if (this.stream is null) { switch (n) { case 6: if (b) { this.stream = File.OpenRead(path); return this.stream; } goto case 7; case 7: this.stream = File.OpenRead(path); break; } }")]
    [TestCase("if (this.stream is null) { switch (n) { case 6: if (b) { goto case 7; } this.stream = File.OpenRead(path); break; case 7: this.stream = File.OpenRead(path); break; } }")]
    public static void WhenInSectionsThatDoNotFollow(string statements)
    {
        var code = EnclosingNullCheckCode.AssertReplace("STATEMENTS", statements);

        RoslynAssert.Valid(Analyzer, code);
    }
}
