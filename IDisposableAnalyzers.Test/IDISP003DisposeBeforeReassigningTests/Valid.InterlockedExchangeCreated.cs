namespace IDisposableAnalyzers.Test.IDISP003DisposeBeforeReassigningTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid<T>
{
    [TestCase("Interlocked.Exchange(ref this.stream, new MemoryStream())?.Dispose();")]
    [TestCase("Interlocked.Exchange(ref this.stream, new MemoryStream())!.Dispose();")]
    [TestCase("var old = Interlocked.Exchange(ref this.stream, new MemoryStream());\r\n            old?.Dispose();")]
    [TestCase("if (Interlocked.Exchange(ref this.stream, new MemoryStream()) is { } old)\r\n            {\r\n                old.Dispose();\r\n            }")]
    [TestCase("this.stream?.Dispose();\r\n            Interlocked.Exchange(ref this.stream, new MemoryStream());")]
    [TestCase("Interlocked.CompareExchange(ref this.stream, new MemoryStream(), null);")]
    [TestCase("Interlocked.Exchange(ref this.stream, null);")]
    public static void InterlockedExchangeCreated(string statement)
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
                    }

                    public void Dispose()
                    {
                        this.stream?.Dispose();
                    }
                }
            }
            """.AssertReplace("Interlocked.Exchange(ref this.stream, new MemoryStream())?.Dispose();", statement);
        RoslynAssert.Valid(Analyzer, code);
    }
}
