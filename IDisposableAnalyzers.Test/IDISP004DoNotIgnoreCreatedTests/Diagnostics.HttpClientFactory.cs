namespace IDisposableAnalyzers.Test.IDISP004DoNotIgnoreCreatedTests;

using System.Linq;
using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    [Test]
    public static void OtherFactoryOfHttpClient()
    {
        var code = """
            namespace N
            {
                using System;
                using System.Threading.Tasks;
                using Library;

                public static class C
                {
                    public static Task<string> M(IOtherFactory factory, Uri uri) => ↓factory.CreateClient().GetStringAsync(uri);
                }
            }
            """;
        var settings = Settings.Default.WithMetadataReferences(x => x.Append(HttpClientFactoryStandIn.Reference));
        RoslynAssert.Diagnostics(new CreationAnalyzer(), ExpectedDiagnostic.Create(Descriptors.IDISP004DoNotIgnoreCreated), [code], settings: settings);
    }
}
