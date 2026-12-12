namespace IDisposableAnalyzers.Test.IDISP003DisposeBeforeReassigningTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    private const string MovedToLocalCode = """
        namespace N;

        using System;
        using System.IO;

        public sealed class C : IDisposable
        {
            private Stream? stream;

            public void Open(string path)
            {
                this.stream?.Dispose();
                this.stream = File.OpenRead(path);
            }

            public Stream? M(string path, bool b, C other)
            {
                if (path.Length > 0)
                {
                    STATEMENTS
                }

                return null;
            }

            public void Dispose() => this.stream?.Dispose();
        }
        """;

    // Nothing disposes the local or gives it away after the assignment.
    [TestCase("if (this.stream is { } x) { ↓this.stream = null; x.Flush(); }")]
    [TestCase("if (this.stream is { } x) { x.Flush(); } ↓this.stream = null;")]
    [TestCase("if (this.stream is { Length: var x }) { ↓this.stream = null; Console.WriteLine(x); }")]
    [TestCase("switch (this.stream) { case FileStream x: ↓this.stream = null; x.Flush(); break; }")]
    [TestCase("switch (this.stream) { case FileStream x: x.Dispose(); break; case { } y: ↓this.stream = null; y.Flush(); break; }")]
    [TestCase("Stream? x; x = this.stream; ↓this.stream = null; x?.Flush();")]
    [TestCase("var x = this.stream; ↓this.stream = null; x?.Flush();")]
    [TestCase("var x = this.stream; if (b) { return x; } ↓this.stream = null;")]
    [TestCase("Stream? x; x = this.stream; if (b) { return x; } ↓this.stream = null;")]
    public static void LocalNotDisposed(string statements)
    {
        var code = MovedToLocalCode.AssertReplace("STATEMENTS", statements);

        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
    }

    // The local holds another value than the one that is lost.
    [TestCase("if (other.stream is { } x) { ↓this.stream = null; x.Dispose(); }")]
    [TestCase("Stream? x; x = other.stream; ↓this.stream = null; x?.Dispose();")]
    [TestCase("Stream? x; x = this.stream; x = null; ↓this.stream = null; x?.Dispose();")]
    [TestCase("Stream? x; x = this.stream; ↓this.stream = null; x = File.OpenRead(path); x.Dispose();")]
    [TestCase("Stream? x = null; if (b) { x = this.stream; } ↓this.stream = null; x?.Dispose();")]
    [TestCase("Stream? x = null; if (b || (x = this.stream) != null) { ↓this.stream = null; x?.Dispose(); }")]
    [TestCase("Stream? x; x = this.stream; this.stream = File.OpenRead(path); ↓this.stream = null; x?.Dispose();")]
    [TestCase("if (this.stream is { } x) { this.stream = File.OpenRead(path); ↓this.stream = null; x.Dispose(); }")]
    [TestCase("Stream? x; ↓this.stream = null; x = this.stream; x?.Dispose();")]
    public static void LocalHoldsOtherValue(string statements)
    {
        var code = MovedToLocalCode.AssertReplace("STATEMENTS", statements);

        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
    }
}
