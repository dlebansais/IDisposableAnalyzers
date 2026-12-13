namespace IDisposableAnalyzers.Test.IDISP004DoNotIgnoreCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid
{
    [TestCase("File.Create(path).Close()")]
    [TestCase("File.CreateText(path).Close()")]
    [TestCase("File.Create(path)?.Close()")]
    [TestCase("new BinaryReader(File.OpenRead(path)).Close()")]
    [TestCase("new StreamReader(path).Close()")]
    public static void Closed(string expression)
    {
        var code = """
            namespace N
            {
                using System.IO;

                public static class C
                {
                    public static void Touch(string path) => File.Create(path).Close();
                }
            }
            """.AssertReplace("File.Create(path).Close()", expression);

        RoslynAssert.Valid(Analyzer, code);
    }
}
