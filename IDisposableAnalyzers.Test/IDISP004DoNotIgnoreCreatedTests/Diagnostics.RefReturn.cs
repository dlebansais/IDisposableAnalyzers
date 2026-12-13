namespace IDisposableAnalyzers.Test.IDISP004DoNotIgnoreCreatedTests;

using System.Linq;
using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    internal static class RefReturn
    {
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP004DoNotIgnoreCreated);

        // The same method is reported when it returns by value.
        [Test]
        public static void ReturnedByValue()
        {
            var binary = BinaryReference.Compile("""
                namespace Library;

                using System.IO;

                public static class Slots
                {
                    private static FileStream stream = File.OpenRead("a");

                    public static FileStream Shared() => stream;
                }
                """);
            var code = """
                namespace N;

                using Library;

                public static class C
                {
                    public static long M() => ↓Slots.Shared().Length;
                }
                """;
            RoslynAssert.Diagnostics(new CreationAnalyzer(), ExpectedDiagnostic, code, settings: Settings.Default.WithMetadataReferences(x => x.Append(binary)));
        }
    }
}
