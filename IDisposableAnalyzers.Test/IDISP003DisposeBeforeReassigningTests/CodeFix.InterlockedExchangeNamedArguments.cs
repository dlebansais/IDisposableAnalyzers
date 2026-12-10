namespace IDisposableAnalyzers.Test.IDISP003DisposeBeforeReassigningTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class CodeFix
{
    [TestCase("Interlocked.Exchange(value: new MemoryStream(), location1: ref this.stream)?.Dispose();")]
    [TestCase("var old = Interlocked.Exchange(value: new MemoryStream(), location1: ref this.stream);\r\n            old?.Dispose();")]
    [TestCase("if (Interlocked.Exchange(value: new MemoryStream(), location1: ref this.stream) is { } old)\r\n            {\r\n                old.Dispose();\r\n            }")]
    public static void ExchangedWithNamedArgumentsAndDisposedThenReassigned(string statement)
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
                        Interlocked.Exchange(value: new MemoryStream(), location1: ref this.stream)?.Dispose();
                        ↓this.stream = new MemoryStream();
                    }

                    public void Dispose()
                    {
                        this.stream?.Dispose();
                    }
                }
            }
            """.AssertReplace("Interlocked.Exchange(value: new MemoryStream(), location1: ref this.stream)?.Dispose();", statement);
        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
    }

    internal static class InterlockedExchangeNamedArguments
    {
        // ReSharper disable once MemberHidesStaticFromOuterClass
        private static readonly ArgumentAnalyzer Analyzer = new();

        [TestCase("Interlocked.Exchange(value: new MemoryStream(), ↓location1: ref this.stream);", "Interlocked.Exchange(value: new MemoryStream(), location1: ref this.stream);")]
        [TestCase("_ = Interlocked.Exchange(value: new MemoryStream(), ↓location1: ref this.stream);", "_ = Interlocked.Exchange(value: new MemoryStream(), location1: ref this.stream);")]
        public static void FieldExchangedWithCreatedNamedArguments(string statement, string fixedStatement)
        {
            var before = @"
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
            Interlocked.Exchange(value: new MemoryStream(), ↓location1: ref this.stream);
        }

        public void Dispose()
        {
            this.stream?.Dispose();
        }
    }
}".AssertReplace("Interlocked.Exchange(value: new MemoryStream(), ↓location1: ref this.stream);", statement);

            var after = @"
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
            this.stream?.Dispose();
            Interlocked.Exchange(value: new MemoryStream(), location1: ref this.stream);
        }

        public void Dispose()
        {
            this.stream?.Dispose();
        }
    }
}".AssertReplace("Interlocked.Exchange(value: new MemoryStream(), location1: ref this.stream);", fixedStatement);

            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
        }
    }
}
