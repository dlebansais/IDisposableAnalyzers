namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid<T>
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

    [TestCase("stream.Reader()")]
    [TestCase("stream.ReaderProperty")]
    [TestCase("stream.ClassicReader()")]
    public static void LocalWrappedByExtensionBlockMember(string expression)
    {
        var code = """
            namespace N
            {
                using System.IO;

                public static class C
                {
                    public static string M()
                    {
                        var stream = File.OpenRead("a.txt");
                        using var reader = stream.Reader();
                        return reader.ReadToEnd();
                    }
                }
            }
            """.AssertReplace("stream.Reader()", expression);

        RoslynAssert.Valid(Analyzer, WrapperExtensions, code);
    }
}
