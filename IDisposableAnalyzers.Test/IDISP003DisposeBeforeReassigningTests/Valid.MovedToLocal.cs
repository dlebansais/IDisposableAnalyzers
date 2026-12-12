namespace IDisposableAnalyzers.Test.IDISP003DisposeBeforeReassigningTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

// ReSharper disable once UnusedTypeParameter
internal static partial class Valid<T>
{
    private const string MovedToLocalCode = """
        namespace N;

        using System;
        using System.Collections.Generic;
        using System.IO;
        using System.Threading.Tasks;

        public sealed class C : IDisposable
        {
            private readonly object gate = new();
            private readonly List<Stream> streams = new();
            private Stream? stream;
            private Stream? other;

            public void Open(string path)
            {
                this.stream?.Dispose();
                this.stream = File.OpenRead(path);
                this.other?.Dispose();
                this.other = File.OpenRead(path);
            }

            public async Task<Stream?> M(string path, bool b)
            {
                await Task.Yield();
                if (path.Length > 0)
                {
                    STATEMENTS
                }

                return null;
            }

            public void Dispose()
            {
                this.stream?.Dispose();
                this.other?.Dispose();
                foreach (var x in this.streams)
                {
                    x.Dispose();
                }
            }
        }
        """;

    [TestCase("if (this.stream is { } x) { this.stream = null; x.Dispose(); }")]
    [TestCase("if (stream is { } x) { this.stream = null; x.Dispose(); }")]
    [TestCase("if (this.stream is FileStream x) { this.stream = null; x.Dispose(); }")]
    [TestCase("if (this.stream is not null and { } x) { this.stream = null; x.Dispose(); }")]
    [TestCase("if (b && this.stream is { } x) { this.stream = null; x.Dispose(); }")]
    [TestCase("if (this.stream is { } x && b) { this.stream = File.OpenRead(path); await x.DisposeAsync(); }")]
    [TestCase("if (this.stream is { } x) { this.stream = null; return x; }")]
    [TestCase("if (this.stream is { } x) { lock (this.gate) { this.stream = null; } x.Dispose(); }")]
    [TestCase("if (this.stream is not { } x) { return null; } this.stream = null; x.Dispose();")]
    [TestCase("if (b || this.stream is not { } x) { return null; } this.stream = null; x.Dispose();")]
    [TestCase("if (this.stream is not { } x) { Console.WriteLine(); } else { this.stream = null; x.Dispose(); }")]
    [TestCase("while (this.stream is { } x) { this.stream = null; x.Dispose(); }")]
    [TestCase("switch (this.stream) { case FileStream x: this.stream = null; x.Dispose(); break; }")]
    [TestCase("switch (this.stream) { case { } x when b: this.stream = null; x.Dispose(); break; }")]
    public static void MovedToPatternVariable(string statements)
    {
        var code = MovedToLocalCode.AssertReplace("STATEMENTS", statements);

        RoslynAssert.Valid(Analyzer, code);
    }

    [TestCase("Stream? x; lock (this.gate) { x = this.stream; this.stream = null; } x?.Dispose();")]
    [TestCase("Stream? x; lock (this.gate) { x = this.stream; this.stream = File.OpenRead(path); } x?.Dispose();")]
    [TestCase("Stream? x = null; x = this.stream; this.stream = null; return x;")]
    [TestCase("FileStream? x; x = (FileStream?)this.stream; this.stream = null; x?.Dispose();")]
    [TestCase("Stream? x; x = this.stream; this.stream = null; using (x) { }")]
    [TestCase("Stream? x; if ((x = this.stream) != null) { this.stream = null; x.Dispose(); }")]
    [TestCase("Stream? x; if (b && (x = this.stream) != null) { this.stream = null; x.Dispose(); }")]
    [TestCase("Stream? x; x = this.stream; this.stream = null; x?.Dispose(); x = null;")]
    [TestCase("foreach (var c in path) { Stream? x; x = this.stream; this.stream = File.OpenRead(path); x?.Dispose(); }")]
    [TestCase("Stream? x = null; foreach (var c in path) { x?.Dispose(); x = this.stream; this.stream = File.OpenRead(path); }")]
    [TestCase("Stream? x; x = this.stream; System.Threading.Interlocked.Exchange(ref this.stream, File.OpenRead(path)); x?.Dispose();")]
    [TestCase("Stream? x; x = this.stream; this.stream = new BufferedStream(x!);")]
    [TestCase("Stream? x; x = this.stream; this.stream = null; this.streams.Add(x!);")]
    [TestCase("Stream? x; x = this.stream; this.streams.Add(x!); this.stream = null;")]
    public static void MovedToAssignedLocal(string statements)
    {
        var code = MovedToLocalCode.AssertReplace("STATEMENTS", statements);

        RoslynAssert.Valid(Analyzer, code);
    }

    [TestCase("var x = this.stream; this.stream = null; return x;")]
    [TestCase("var x = this.stream; this.stream = null; x?.Dispose();")]
    [TestCase("var x = this.stream; var n = x?.Length; this.stream = null; return x;")]
    [TestCase("var x = this.stream!; this.stream = null; this.streams.Add(x);")]
    [TestCase("var x = this.stream!; this.streams.Add(x); this.stream = null;")]
    [TestCase("var x = this.stream; var y = x; this.stream = null; y?.Dispose();")]
    [TestCase("var x = this.stream; this.stream = null; this.other?.Dispose(); this.other = x;")]
    [TestCase("var x = this.stream; this.stream = this.other; this.other = x;")]
    [TestCase("var x = this.stream; this.stream = null; if (b) { return x; } x?.Dispose();")]
    [TestCase("if (b) { var x = this.stream; this.stream = null; x?.Dispose(); } else { var x = this.stream; this.stream = null; x?.Dispose(); }")]
    public static void MovedToDeclaredLocal(string statements)
    {
        var code = MovedToLocalCode.AssertReplace("STATEMENTS", statements);

        RoslynAssert.Valid(Analyzer, code);
    }

    [TestCase("var result = temp; temp = null; return result;")]
    [TestCase("FileStream result; result = temp; temp = null; return result;")]
    public static void FactoryMovesLocalToReturnedLocal(string statements)
    {
        var code = """
            namespace N;

            using System.IO;

            public static class C
            {
                public static FileStream M(string path)
                {
                    FileStream? temp = null;
                    try
                    {
                        temp = File.OpenRead(path);
                        temp.ReadByte();
                        STATEMENTS
                    }
                    finally
                    {
                        temp?.Dispose();
                    }
                }
            }
            """.AssertReplace("STATEMENTS", statements);

        RoslynAssert.Valid(Analyzer, code);
    }
}
