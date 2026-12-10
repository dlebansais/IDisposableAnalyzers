namespace IDisposableAnalyzers.Test.IDISP004DoNotIgnoreCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid
{
    private const string WrapperExtensions = """
        namespace N
        {
            using System.IO;

            public static class E
            {
                extension(Stream stream)
                {
                    public StreamReader Reader() => new StreamReader(stream);

                    public StreamReader ReaderProperty => new StreamReader(stream);
                }

                public static StreamReader ClassicReader(this Stream stream) => new StreamReader(stream);
            }
        }
        """;

    [TestCase("File.OpenRead(\"a.txt\").Reader()")]
    [TestCase("File.OpenRead(\"a.txt\").ReaderProperty")]
    [TestCase("File.OpenRead(\"a.txt\").ClassicReader()")]
    public static void CreatedWrappedByExtensionBlockMember(string expression)
    {
        var code = """
            namespace N
            {
                using System.IO;

                public static class C
                {
                    public static string M()
                    {
                        using var reader = File.OpenRead("a.txt").Reader();
                        return reader.ReadToEnd();
                    }
                }
            }
            """.AssertReplace("File.OpenRead(\"a.txt\").Reader()", expression);

        RoslynAssert.Valid(Analyzer, WrapperExtensions, code);
    }
}
