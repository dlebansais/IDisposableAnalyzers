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
}
