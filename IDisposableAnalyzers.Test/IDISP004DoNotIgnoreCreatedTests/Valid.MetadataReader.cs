namespace IDisposableAnalyzers.Test.IDISP004DoNotIgnoreCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid
{
    [TestCase("new PEReader(File.OpenRead(path))")]
    [TestCase("new PEReader(File.OpenRead(path), PEStreamOptions.Default, 1)")]
    [TestCase("new PEReader(File.OpenRead(path), PEStreamOptions.PrefetchEntireImage)")]
    [TestCase("MetadataReaderProvider.FromPortablePdbStream(File.OpenRead(path))")]
    [TestCase("MetadataReaderProvider.FromPortablePdbStream(size: 1, stream: File.OpenRead(path))")]
    [TestCase("MetadataReaderProvider.FromMetadataStream(File.OpenRead(path), MetadataStreamOptions.Default)")]
    public static void StreamOwnedByMetadataReader(string expression)
    {
        var code = """
            namespace N
            {
                using System.IO;
                using System.Reflection.Metadata;
                using System.Reflection.PortableExecutable;

                public static class C
                {
                    public static PEReader? Reader { get; set; }

                    public static MetadataReader? Metadata { get; set; }

                    public static void M(string path)
                    {
                        using var reader = EXPRESSION;
                        reader.GetMetadataReader();
                    }
                }
            }
            """.AssertReplace("EXPRESSION", expression);

        RoslynAssert.Valid(Analyzer, code);
    }

    // The body of the method tells that the result owns the stream, the options are only passed on.
    [TestCase("Wrap(File.OpenRead(path), options)")]
    [TestCase("Read(File.OpenRead(path), options)")]
    [TestCase("Provide(File.OpenRead(path), metadataOptions)")]
    [TestCase("Wrap(File.OpenRead(path), PEStreamOptions.PrefetchEntireImage)")]
    public static void StreamGivenToMethodWithOptions(string expression)
    {
        var code = """
            namespace N
            {
                using System;
                using System.IO;
                using System.Reflection.Metadata;
                using System.Reflection.PortableExecutable;

                public sealed class Holder : IDisposable
                {
                    private readonly PEReader reader;

                    public Holder(PEReader reader)
                    {
                        this.reader = reader;
                    }

                    public void Dispose() => this.reader.Dispose();
                }

                public static class C
                {
                    public static IDisposable M(string path, PEStreamOptions options, MetadataStreamOptions metadataOptions) => EXPRESSION;

                    private static Holder Wrap(Stream stream, PEStreamOptions options) => new Holder(new PEReader(stream, options));

                    private static PEReader Read(Stream stream, PEStreamOptions options) => new PEReader(stream, options);

                    private static MetadataReaderProvider Provide(Stream stream, MetadataStreamOptions options) => MetadataReaderProvider.FromMetadataStream(stream, options);
                }
            }
            """.AssertReplace("EXPRESSION", expression);

        RoslynAssert.Valid(Analyzer, code);
    }
}
