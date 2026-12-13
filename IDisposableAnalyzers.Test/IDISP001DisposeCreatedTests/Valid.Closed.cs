namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

// ReSharper disable once UnusedTypeParameter
internal static partial class Valid<T>
{
    // The Close method of the streams, readers and writers of System.IO is the same as Dispose.
    [TestCase("var x = File.Create(path); x.Close();")]
    [TestCase("Stream? x = File.Create(path); x?.Close();")]
    [TestCase("object x = File.Create(path); ((Stream)x).Close();")]
    [TestCase("var x = File.Create(path); try { x.Flush(); } finally { x.Close(); }")]
    [TestCase("FileStream? x = null; try { x = File.Create(path); } finally { x?.Close(); }")]
    [TestCase("var x = new StreamWriter(path); try { x.Write(1); } finally { x.Close(); }")]
    [TestCase("var x = new StreamReader(path); x.Read(); x.Close();")]
    [TestCase("TextReader x = new StringReader(path); x.Close();")]
    [TestCase("TextWriter x = new StringWriter(); x.Close();")]
    [TestCase("var x = new BinaryReader(File.OpenRead(path)); x.Close();")]
    [TestCase("var x = new BinaryWriter(File.OpenWrite(path)); x.Close();")]
    [TestCase("var x = new MyStream(); x.Close();")]
    [TestCase("var x = new StreamReader(File.OpenRead(path)); Release(x);")]
    public static void Closed(string statements)
    {
        var code = """
            namespace N
            {
                using System.IO;

                public static class C
                {
                    public static void M(string path)
                    {
                        STATEMENTS
                    }

                    private static void Release(TextReader reader) => reader.Close();
                }

                public class MyStream : MemoryStream
                {
                    public override void Close() => base.Close();
                }
            }
            """.AssertReplace("STATEMENTS", statements);

        RoslynAssert.Valid(Analyzer, code);
    }
}
