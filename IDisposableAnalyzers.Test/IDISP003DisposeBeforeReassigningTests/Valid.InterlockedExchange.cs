namespace IDisposableAnalyzers.Test.IDISP003DisposeBeforeReassigningTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid<T>
{
    [TestCase("Interlocked.Exchange(ref this.stream, null)?.Dispose();")]
    [TestCase("Interlocked.Exchange(ref stream, null)?.Dispose();")]
    [TestCase("Interlocked.Exchange(ref this.stream, null)!.Dispose();")]
    [TestCase("(Interlocked.Exchange(ref this.stream, null) as IDisposable)?.Dispose();")]
    [TestCase("(Interlocked.Exchange(ref this.stream, null))?.Dispose();")]
    public static void InterlockedExchangeDisposeThenAssign(string dispose)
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
                        Interlocked.Exchange(ref this.stream, null)?.Dispose();
                        this.stream = new MemoryStream();
                    }

                    public void Dispose()
                    {
                        this.stream?.Dispose();
                    }
                }
            }
            """.AssertReplace("Interlocked.Exchange(ref this.stream, null)?.Dispose();", dispose);
        RoslynAssert.Valid(Analyzer, code);
    }

    [TestCase("var old = Interlocked.Exchange(ref this.stream, null);\r\n            old?.Dispose();")]
    [TestCase("Stream? old = Interlocked.Exchange(ref stream, null);\r\n            old?.Dispose();")]
    [TestCase("var old = Interlocked.Exchange(ref this.stream, null);\r\n            if (old is not null)\r\n            {\r\n                old.Dispose();\r\n            }")]
    [TestCase("if (Interlocked.Exchange(ref this.stream, null) is { } old)\r\n            {\r\n                old.Dispose();\r\n            }")]
    public static void InterlockedExchangeToLocalDisposeThenAssign(string dispose)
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

                    public void Reset(string path)
                    {
                        var old = Interlocked.Exchange(ref this.stream, null);
                        old?.Dispose();
                        this.stream = File.OpenRead(path);
                    }

                    public void Dispose()
                    {
                        this.stream?.Dispose();
                    }
                }
            }
            """.AssertReplace("var old = Interlocked.Exchange(ref this.stream, null);\r\n            old?.Dispose();", dispose);
        RoslynAssert.Valid(Analyzer, code);
    }
}
