namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid<T>
{
    [TestCase("new BufferedStream(stream)")]
    [TestCase("new System.IO.Compression.BrotliStream(stream, System.IO.Compression.CompressionMode.Decompress)")]
    [TestCase("new System.IO.Compression.ZLibStream(stream, System.IO.Compression.CompressionMode.Decompress)")]
    [TestCase("new System.IO.Compression.ZipArchive(stream)")]
    [TestCase("new System.Net.Http.StreamContent(stream)")]
    [TestCase("new System.IO.Compression.GZipStream(stream, System.IO.Compression.CompressionMode.Decompress)")]
    public static void LocalWrappedByStreamWrapper(string expression)
    {
        var code = @"
namespace N
{
    using System;
    using System.IO;

    public static class C
    {
        public static void M(string path)
        {
            var stream = File.OpenRead(path);
            using var wrapper = new BufferedStream(stream);
            GC.KeepAlive(wrapper);
        }
    }
}".AssertReplace("new BufferedStream(stream)", expression);

        RoslynAssert.Valid(Analyzer, code);
    }
}
