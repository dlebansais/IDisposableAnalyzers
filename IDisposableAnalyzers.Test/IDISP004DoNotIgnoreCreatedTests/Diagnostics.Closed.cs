namespace IDisposableAnalyzers.Test.IDISP004DoNotIgnoreCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    [TestCase("↓System.IO.File.Create(path).Flush()")]
    [TestCase("↓new Closable().Close()")]
    [TestCase("new System.IO.StreamReader(↓System.IO.File.OpenRead(path), leaveOpen: true).Close()")]
    public static void NotClosed(string expression)
    {
        var code = """
            namespace N
            {
                using System;

                public static class C
                {
                    public static void M(string path) => EXPRESSION;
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
            }
            """.AssertReplace("EXPRESSION", expression);

        RoslynAssert.Diagnostics(new CreationAnalyzer(), ExpectedDiagnostic.Create(Descriptors.IDISP004DoNotIgnoreCreated), code);
    }
}
