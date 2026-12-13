namespace IDisposableAnalyzers.Test.IDISP004DoNotIgnoreCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    [TestCase("new PEReader(↓File.OpenRead(path), PEStreamOptions.LeaveOpen)")]
    [TestCase("new PEReader(↓File.OpenRead(path), options)")]
    [TestCase("MetadataReaderProvider.FromPortablePdbStream(↓File.OpenRead(path), MetadataStreamOptions.LeaveOpen)")]
    [TestCase("MetadataReaderProvider.FromMetadataStream(↓File.OpenRead(path), MetadataStreamOptions.LeaveOpen | MetadataStreamOptions.PrefetchMetadata)")]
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
                        using var reader = EXPRESSION;
                        reader.GetMetadataReader();
                    }
                }
            }
            """.AssertReplace("EXPRESSION", expression);

        RoslynAssert.Diagnostics(new CreationAnalyzer(), ExpectedDiagnostic.Create(Descriptors.IDISP004DoNotIgnoreCreated), code);
    }

    [TestCase("Wrap(↓File.OpenRead(path), PEStreamOptions.LeaveOpen)")]
    [TestCase("Read(↓File.OpenRead(path), PEStreamOptions.LeaveOpen | PEStreamOptions.PrefetchMetadata)")]
    public static void StreamLeftOpenByMethodWithOptions(string expression)
    {
        var code = """
            namespace N
            {
                using System;
                using System.IO;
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
                    public static IDisposable M(string path) => EXPRESSION;

                    private static Holder Wrap(Stream stream, PEStreamOptions options) => new Holder(new PEReader(stream, options));

                    private static PEReader Read(Stream stream, PEStreamOptions options) => new PEReader(stream, options);
                }
            }
            """.AssertReplace("EXPRESSION", expression);

        RoslynAssert.Diagnostics(new CreationAnalyzer(), ExpectedDiagnostic.Create(Descriptors.IDISP004DoNotIgnoreCreated), code);
    }
}
