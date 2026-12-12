namespace IDisposableAnalyzers.Test.IDISP003DisposeBeforeReassigningTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    private const string HandedOffCode = """
        namespace N;

        using System;
        using System.Collections.Generic;
        using System.IO;
        using System.IO.Compression;

        public sealed class C : IDisposable
        {
            private readonly List<Stream> streams = new();
            private Stream? field;

            public object? M(string path, bool b, bool leaveOpen, C other)
            {
                STATEMENTS
            }

            public void Dispose()
            {
                this.field?.Dispose();
                this.field = null;
                foreach (var stream in this.streams)
                {
                    stream.Dispose();
                }
            }

            public static Type[] Types => [typeof(List<int>), typeof(GZipStream)];

            private static Stream Open(Stream? previous, string path) => File.OpenRead(path + previous?.Length);

            private static void Log(Func<Stream> stream)
            {
            }
        }
        """;

    // The new value does not own the previous one, or only in one branch.
    [TestCase("↓stream = new GZipStream(stream, CompressionMode.Decompress, leaveOpen: true);")]
    [TestCase("↓stream = new GZipStream(stream, CompressionMode.Decompress, leaveOpen);")]
    [TestCase("↓stream = new StreamReader(stream, leaveOpen: true).BaseStream;")]
    [TestCase("↓stream = b ? new GZipStream(stream, CompressionMode.Decompress) : File.OpenRead(path);")]
    [TestCase("↓stream = path switch { \"a\" => new GZipStream(stream, CompressionMode.Decompress), _ => File.OpenRead(path) };")]
    [TestCase("↓stream = Open(stream, path);")]
    [TestCase("↓stream = File.OpenRead(path + stream.Length);")]
    [TestCase("stream = new BufferedStream(stream); ↓stream = File.OpenRead(path);")]
    public static void LocalNotGivenToAssignedValue(string statements)
    {
        var code = HandedOffCode.AssertReplace("STATEMENTS", $"Stream? stream = File.OpenRead(path); {statements} return stream;");

        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
    }

    // The value is not always handed off before the assignment, or another value is.
    [TestCase("var reader = new StreamReader(stream, leaveOpen: true); ↓stream = null; return reader;")]
    [TestCase("if (b) { this.streams.Add(stream); } ↓stream = null; return null;")]
    [TestCase("if (b) { return stream; } ↓stream = null; return null;")]
    [TestCase("_ = b && Add(stream); ↓stream = null; return null; bool Add(Stream x) { this.streams.Add(x); return true; }")]
    [TestCase("try { this.streams.Add(stream); } catch (Exception) { } ↓stream = null; return null;")]
    [TestCase("foreach (var c in path) { this.streams.Add(stream); } ↓stream = null; return null;")]
    [TestCase("Action a = () => this.streams.Add(stream); ↓stream = null; return a;")]
    [TestCase("Log(() => stream); ↓stream = null; return null;")]
    [TestCase("↓stream = null; this.streams.Add(stream!); return null;")]
    [TestCase("this.streams.Add(stream); stream = File.OpenRead(path); ↓stream = null; return null;")]
    [TestCase("this.streams.Add(stream); if (b) { stream = File.OpenRead(path); } ↓stream = null; return null;")]
    [TestCase("this.streams.Add(stream); foreach (var c in path) { ↓stream = File.OpenRead(path); } return null;")]
    [TestCase("this.streams.Add(stream); again: ↓stream = File.OpenRead(path); if (stream.Length == 0) { goto again; } return null;")]
    public static void LocalNotAlwaysHandedOffBefore(string statements)
    {
        var code = HandedOffCode.AssertReplace("STATEMENTS", $"Stream? stream = File.OpenRead(path); {statements}");

        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
    }

    [TestCase("this.field?.Dispose(); this.field = File.OpenRead(path); ↓this.field = new BufferedStream(other.field!); return null;")]
    [TestCase("this.field?.Dispose(); this.field = File.OpenRead(path); this.streams.Add(other.field!); ↓this.field = null; return null;")]
    public static void MemberOfOtherInstanceHandedOff(string statements)
    {
        var code = HandedOffCode.AssertReplace("STATEMENTS", statements);

        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
    }
}
