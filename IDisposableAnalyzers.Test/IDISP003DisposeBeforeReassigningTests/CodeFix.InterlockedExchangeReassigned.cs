namespace IDisposableAnalyzers.Test.IDISP003DisposeBeforeReassigningTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class CodeFix
{
    [TestCase("Interlocked.Exchange(ref this.stream, new MemoryStream())?.Dispose();")]
    [TestCase("Interlocked.Exchange(ref this.stream, new MemoryStream())!.Dispose();")]
    [TestCase("(Interlocked.Exchange(ref this.stream, File.OpenRead(string.Empty)) as IDisposable)?.Dispose();")]
    [TestCase("var old = Interlocked.Exchange(ref this.stream, new MemoryStream());\r\n            old?.Dispose();")]
    [TestCase("if (Interlocked.Exchange(ref this.stream, new MemoryStream()) is { } old)\r\n            {\r\n                old.Dispose();\r\n            }")]
    public static void ExchangedWithCreatedAndDisposedThenReassigned(string statement)
    {
        var code = """
            namespace N
            {
                using System;
                using System.IO;
                using System.Threading;

                public sealed class C : IDisposable
                {
                    private Stream? stream = new MemoryStream();

                    public void Reset()
                    {
                        Interlocked.Exchange(ref this.stream, new MemoryStream())?.Dispose();
                        ↓this.stream = new MemoryStream();
                    }

                    public void Dispose()
                    {
                        this.stream?.Dispose();
                    }
                }
            }
            """.AssertReplace("Interlocked.Exchange(ref this.stream, new MemoryStream())?.Dispose();", statement);
        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
    }
}
