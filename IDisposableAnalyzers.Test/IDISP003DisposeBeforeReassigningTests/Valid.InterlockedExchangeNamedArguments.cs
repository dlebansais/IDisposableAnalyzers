namespace IDisposableAnalyzers.Test.IDISP003DisposeBeforeReassigningTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid<T>
{
    [TestCase("Interlocked.Exchange(value: null, location1: ref this.stream)?.Dispose();\r\n            this.stream = new MemoryStream();")]
    [TestCase("var old = Interlocked.Exchange(value: null, location1: ref this.stream);\r\n            old?.Dispose();\r\n            this.stream = new MemoryStream();")]
    [TestCase("Interlocked.Exchange(value: new MemoryStream(), location1: ref this.stream)?.Dispose();")]
    [TestCase("var old = Interlocked.Exchange(value: new MemoryStream(), location1: ref this.stream);\r\n            old?.Dispose();")]
    [TestCase("Interlocked.CompareExchange(comparand: null, value: new MemoryStream(), location1: ref this.stream);")]
    public static void InterlockedExchangeNamedArguments(string statement)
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
                        Interlocked.Exchange(value: null, location1: ref this.stream)?.Dispose();
                    }

                    public void Dispose()
                    {
                        this.stream?.Dispose();
                    }
                }
            }
            """.AssertReplace("Interlocked.Exchange(value: null, location1: ref this.stream)?.Dispose();", statement);
        RoslynAssert.Valid(Analyzer, code);
    }
}
