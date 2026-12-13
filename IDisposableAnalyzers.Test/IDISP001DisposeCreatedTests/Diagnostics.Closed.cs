namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    // A connection can be opened again after Close, and nothing is known about the Close method of other types.
    [TestCase("System.Data.Common.DbProviderFactory factory", "↓var x = factory.CreateConnection(); x?.Close();")]
    [TestCase("string path", "↓var x = new Closable(); x.Close();")]
    [TestCase("string path", "↓var x = new HidingStream(); x.Close();")]
    [TestCase("string path", "↓var x = new OverloadingStream(); x.Close(1);")]
    [TestCase("string path", "↓var x = File.Create(path); x.Flush();")]
    [TestCase("string path, Stream other", "↓var x = File.Create(path); other.Close();")]
    public static void NotClosed(string parameters, string statements)
    {
        var code = """
            namespace N
            {
                using System;
                using System.IO;

                public static class C
                {
                    public static void M(string path)
                    {
                        STATEMENTS
                    }
                }

                public class Closable : IDisposable
                {
                    public void Close()
                    {
                    }

                    public void Dispose()
                    {
                    }
                }

                public class HidingStream : MemoryStream
                {
                    public new void Close()
                    {
                    }
                }

                public class OverloadingStream : MemoryStream
                {
                    public void Close(int timeout)
                    {
                    }
                }
            }
            """.AssertReplace("string path", parameters)
               .AssertReplace("STATEMENTS", statements);

        RoslynAssert.Diagnostics(new LocalDeclarationAnalyzer(), ExpectedDiagnostic.Create(Descriptors.IDISP001DisposeCreated), code);
    }
}
