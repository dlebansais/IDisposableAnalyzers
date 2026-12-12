namespace IDisposableAnalyzers.Test.IDISP003DisposeBeforeReassigningTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

// ReSharper disable once UnusedTypeParameter
internal static partial class Valid<T>
{
    private const string HandedOffCode = """
        namespace N;

        using System;
        using System.Collections.Generic;
        using System.IO;
        using System.IO.Compression;
        using System.Net.Http;
        using System.Threading;

        public sealed class C : IDisposable
        {
            private readonly List<Stream> streams = new();
            private Stream? field;

            public Stream? Property { get; private set; }

            public object? M(string path, bool b, int n)
            {
                STATEMENTS
            }

            public void Dispose()
            {
                this.field?.Dispose();
                this.field = null;
                this.Property?.Dispose();
                foreach (var stream in this.streams)
                {
                    stream.Dispose();
                }
            }

            public static Type[] Types => [typeof(List<int>), typeof(GZipStream), typeof(HttpClient), typeof(Interlocked)];

            private static Stream Wrap(Stream inner) => new GZipStream(inner, CompressionMode.Decompress);

            private static bool TryOpen(string path, out Stream? result)
            {
                result = File.Exists(path) ? File.OpenRead(path) : null;
                return result is not null;
            }
        }

        public static class Extensions
        {
            public static Stream Buffered(this Stream inner) => new BufferedStream(inner);
        }
        """;

    [TestCase("if (b) { stream = new GZipStream(stream, CompressionMode.Decompress); }")]
    [TestCase("stream = new GZipStream(stream, CompressionMode.Decompress, leaveOpen: false);")]
    [TestCase("stream = new BufferedStream(stream);")]
    [TestCase("stream = new BufferedStream(new GZipStream(stream, CompressionMode.Decompress));")]
    [TestCase("stream = (new BufferedStream((Stream)stream!));")]
    [TestCase("stream = b ? new GZipStream(stream, CompressionMode.Decompress) : stream;")]
    [TestCase("stream = b ? stream : new GZipStream(stream, CompressionMode.Decompress);")]
    [TestCase("stream = path switch { \"a\" => new GZipStream(stream, CompressionMode.Decompress), \"b\" => throw new ArgumentException(path), _ => stream };")]
    [TestCase("stream = Wrap(stream);")]
    [TestCase("stream = stream.Buffered();")]
    [TestCase("stream = Extensions.Buffered(stream);")]
    [TestCase("foreach (var c in path) { stream = new BufferedStream(stream); }")]
    [TestCase("(stream, n) = (new BufferedStream(stream), 1);")]
    public static void LocalGivenToAssignedValue(string statement)
    {
        var code = HandedOffCode.AssertReplace("STATEMENTS", $"Stream stream = File.OpenRead(path); {statement} return stream;");

        RoslynAssert.Valid(Analyzer, code);
    }

    [TestCase("this.field?.Dispose(); this.field = File.OpenRead(path); this.field = new BufferedStream(this.field);")]
    [TestCase("this.field?.Dispose(); this.field = File.OpenRead(path); field = new BufferedStream(this.field);")]
    [TestCase("this.Property?.Dispose(); this.Property = File.OpenRead(path); this.Property = new BufferedStream(this.Property);")]
    [TestCase("this.field?.Dispose(); this.field = File.OpenRead(path); Interlocked.Exchange(ref this.field, new BufferedStream(this.field));")]
    public static void MemberGivenToAssignedValue(string statements)
    {
        var code = HandedOffCode.AssertReplace("STATEMENTS", $"{statements} return null;");

        RoslynAssert.Valid(Analyzer, code);
    }

    [TestCase("stream = null;")]
    [TestCase("stream = File.OpenRead(path); this.streams.Add(stream);")]
    [TestCase("if (b) { stream = null; }")]
    [TestCase("stream = null; stream = File.OpenRead(path); this.streams.Add(stream);")]
    [TestCase("TryOpen(path, out stream); this.streams.Add(stream!);")]
    [TestCase("Interlocked.Exchange(ref stream, File.OpenRead(path)); this.streams.Add(stream);")]
    public static void LocalGivenToOwnerBefore(string statements)
    {
        var code = HandedOffCode.AssertReplace("STATEMENTS", $"Stream? stream = File.OpenRead(path); var reader = new StreamReader(stream); {statements} return reader;");

        RoslynAssert.Valid(Analyzer, code);
    }

    [TestCase("this.streams.Add(stream);")]
    [TestCase("this.streams.Add(new BufferedStream(stream));")]
    [TestCase("{ this.streams.Add(stream); }")]
    [TestCase("lock (path) { this.streams.Add(stream); }")]
    [TestCase("try { this.streams.Add(stream); } finally { Console.WriteLine(path); }")]
    [TestCase("if (this.streams.Remove(stream)) { } this.streams.Add(stream);")]
    [TestCase("using (var reader = new StreamReader(stream)) { reader.Read(); }")]
    [TestCase("this.field?.Dispose(); this.field = stream;")]
    public static void LocalStoredBefore(string statement)
    {
        var code = HandedOffCode.AssertReplace("STATEMENTS", $"Stream? stream = File.OpenRead(path); {statement} stream = null; return null;");

        RoslynAssert.Valid(Analyzer, code);
    }

    [Test]
    public static void LocalGivenToResourceOfUsingStatement()
    {
        var code = HandedOffCode.AssertReplace("STATEMENTS", "Stream? stream = File.OpenRead(path); using (var reader = new StreamReader(stream)) { stream = null; return reader.Read(); }");

        RoslynAssert.Valid(Analyzer, code);
    }

    [Test]
    public static void LocalStoredInSwitchSectionBefore()
    {
        var code = HandedOffCode.AssertReplace("STATEMENTS", "Stream? stream = File.OpenRead(path); switch (n) { case 1: this.streams.Add(stream); stream = null; break; } return stream;");

        RoslynAssert.Valid(Analyzer, code);
    }

    [Test]
    public static void MemberStoredBefore()
    {
        var code = HandedOffCode.AssertReplace("STATEMENTS", "this.field?.Dispose(); this.field = File.OpenRead(path); this.streams.Add(this.field); this.field = File.OpenRead(path); return null;");

        RoslynAssert.Valid(Analyzer, code);
    }

    [Test]
    public static void MessageHandlerChain()
    {
        var code = HandedOffCode.AssertReplace("STATEMENTS", "HttpMessageHandler h = new HttpClientHandler(); if (b) { var handler = new Decorator(); handler.InnerHandler = h; h = handler; } return new HttpClient(h);")
                                .AssertReplace("public static class Extensions", "public sealed class Decorator : DelegatingHandler { }\n\npublic static class Extensions");

        RoslynAssert.Valid(Analyzer, code);
    }

    [Test]
    public static void SetToNullInTryWhenReaderOwnsStream()
    {
        var code = """
            namespace N;

            using System.IO;

            public static class C
            {
                public static StreamReader M(string path)
                {
                    FileStream? stream = null;
                    try
                    {
                        stream = File.OpenRead(path);
                        StreamReader reader = new StreamReader(stream);
                        stream = null;
                        return reader;
                    }
                    finally
                    {
                        stream?.Dispose();
                    }
                }
            }
            """;

        RoslynAssert.Valid(Analyzer, code);
    }

    [Test]
    public static void TopLevelStatementsGivenToOwnerBefore()
    {
        var code = """
            using System;
            using System.IO;

            Stream? stream = File.OpenRead("a");
            using var reader = new StreamReader(stream);
            stream = null;
            Console.WriteLine(reader.Read());
            """;

        RoslynAssert.Valid(Analyzer, code, settings: Settings.Default.WithCompilationOptions(x => x.WithOutputKind(Microsoft.CodeAnalysis.OutputKind.ConsoleApplication)));
    }
}
