namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    [TestCase("new PEReader(stream, PEStreamOptions.LeaveOpen)")]
    [TestCase("new PEReader(stream, PEStreamOptions.LeaveOpen | PEStreamOptions.PrefetchMetadata, 1)")]
    [TestCase("new PEReader(stream, options)")]
    [TestCase("MetadataReaderProvider.FromPortablePdbStream(stream, MetadataStreamOptions.LeaveOpen)")]
    [TestCase("MetadataReaderProvider.FromMetadataStream(stream, MetadataStreamOptions.LeaveOpen | MetadataStreamOptions.PrefetchMetadata)")]
    public static void StreamLeftOpenByMetadataReader(string expression)
    {
        var code = """
            namespace N
            {
                using System.IO;
                using System.Reflection.Metadata;
                using System.Reflection.PortableExecutable;

                public static class C
                {
                    public static MetadataReader? Metadata { get; set; }

                    public static void M(string path, PEStreamOptions options)
                    {
                        ↓var stream = File.OpenRead(path);
                        using var reader = EXPRESSION;
                        reader.GetMetadataReader();
                    }
                }
            }
            """.AssertReplace("EXPRESSION", expression);

        RoslynAssert.Diagnostics(new LocalDeclarationAnalyzer(), ExpectedDiagnostic.Create(Descriptors.IDISP001DisposeCreated), code);
    }
}
