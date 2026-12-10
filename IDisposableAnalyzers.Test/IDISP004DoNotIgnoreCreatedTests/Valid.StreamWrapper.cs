namespace IDisposableAnalyzers.Test.IDISP004DoNotIgnoreCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid
{
    [TestCase("new BufferedStream(File.OpenRead(path))")]
    [TestCase("new System.IO.Compression.BrotliStream(File.OpenRead(path), System.IO.Compression.CompressionMode.Decompress)")]
    [TestCase("new System.IO.Compression.ZLibStream(File.OpenRead(path), System.IO.Compression.CompressionMode.Decompress)")]
    [TestCase("new System.IO.Compression.ZipArchive(File.OpenRead(path))")]
    [TestCase("new System.Net.Http.StreamContent(File.OpenRead(path))")]
    [TestCase("new System.IO.Compression.GZipStream(File.OpenRead(path), System.IO.Compression.CompressionMode.Decompress)")]
    public static void InlineStreamWrappedByStreamWrapper(string expression)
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
            using var wrapper = new BufferedStream(File.OpenRead(path));
            GC.KeepAlive(wrapper);
        }
    }
}".AssertReplace("new BufferedStream(File.OpenRead(path))", expression);

        RoslynAssert.Valid(Analyzer, code);
    }
}
