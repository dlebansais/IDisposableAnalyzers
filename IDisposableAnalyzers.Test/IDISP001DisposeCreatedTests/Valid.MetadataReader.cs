namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

// ReSharper disable once UnusedTypeParameter
internal static partial class Valid<T>
{
    [TestCase("new PEReader(stream)")]
    [TestCase("new PEReader(stream, PEStreamOptions.PrefetchMetadata)")]
    [TestCase("MetadataReaderProvider.FromPortablePdbStream(stream)")]
    [TestCase("MetadataReaderProvider.FromMetadataStream(stream, MetadataStreamOptions.PrefetchMetadata)")]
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
                        var stream = File.OpenRead(path);
                        using var reader = EXPRESSION;
                        reader.GetMetadataReader();
                    }
                }
            }
            """.AssertReplace("EXPRESSION", expression);

        RoslynAssert.Valid(Analyzer, Descriptor, code);
    }
}
