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
}
