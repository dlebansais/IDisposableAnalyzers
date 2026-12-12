namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

// ReSharper disable once UnusedTypeParameter
internal static partial class Valid<T>
{
    [TestCase("stream = new GZipStream(stream, CompressionMode.Decompress); int x = stream.ReadByte(); stream.Dispose(); return x;")]
    [TestCase("if (b) { stream = new GZipStream(stream, CompressionMode.Decompress); } int x = stream.ReadByte(); stream.Dispose(); return x;")]
    [TestCase("if (b) { stream = new GZipStream(stream, CompressionMode.Decompress); } return stream;")]
    [TestCase("if (b) { stream = new GZipStream(stream, CompressionMode.Decompress); } return new StreamReader(stream);")]
    [TestCase("if (b) { stream = new GZipStream(stream, CompressionMode.Decompress); } using (stream) { return stream.ReadByte(); }")]
    [TestCase("if (b) { stream = new GZipStream(stream, CompressionMode.Decompress); } using var reader = new StreamReader(stream); return reader.Read();")]
    [TestCase("stream = new BufferedStream(stream); stream = new GZipStream(stream, CompressionMode.Decompress); return stream;")]
    [TestCase("foreach (var c in path) { stream = new BufferedStream(stream); } return stream;")]
    [TestCase("try { stream = new BufferedStream(stream); return stream.ReadByte(); } finally { stream.Dispose(); }")]
    [TestCase("return stream = new BufferedStream(stream);")]
    [TestCase("return new StreamReader(stream = new BufferedStream(stream));")]
    [TestCase("this.field?.Dispose(); this.field = stream = new BufferedStream(stream); return null;")]
    public static void WrappedInPlace(string statements)
    {
        var code = """
            namespace N;

            using System;
            using System.IO;
            using System.IO.Compression;

            public sealed class C : IDisposable
            {
                public Stream? field;

                public object? M(string path, bool b)
                {
                    Stream stream = File.OpenRead(path);
                    STATEMENTS
                }

                public static Type Type => typeof(GZipStream);

                public void Dispose() => this.field?.Dispose();
            }
            """.AssertReplace("STATEMENTS", statements);

        RoslynAssert.Valid(Analyzer, code);
    }
}
