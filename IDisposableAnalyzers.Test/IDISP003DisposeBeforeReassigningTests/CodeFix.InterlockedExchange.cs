namespace IDisposableAnalyzers.Test.IDISP003DisposeBeforeReassigningTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class CodeFix
{
    internal static class InterlockedExchange
    {
        // ReSharper disable once MemberHidesStaticFromOuterClass
        private static readonly ArgumentAnalyzer Analyzer = new();

        [TestCase("Interlocked.Exchange(↓ref this.stream, new MemoryStream());", "Interlocked.Exchange(ref this.stream, new MemoryStream());")]
        [TestCase("_ = Interlocked.Exchange(↓ref this.stream, new MemoryStream());", "_ = Interlocked.Exchange(ref this.stream, new MemoryStream());")]
        [TestCase("Interlocked.Exchange(↓ref this.stream, File.OpenRead(string.Empty));", "Interlocked.Exchange(ref this.stream, File.OpenRead(string.Empty));")]
        public static void FieldExchangedWithCreatedResultDiscarded(string statement, string fixedStatement)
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
            Interlocked.Exchange(↓ref this.stream, new MemoryStream());
        }

        public void Dispose()
        {
            this.stream?.Dispose();
        }
    }
}".AssertReplace("Interlocked.Exchange(↓ref this.stream, new MemoryStream());", statement);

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
            Interlocked.Exchange(ref this.stream, new MemoryStream());
        }

        public void Dispose()
        {
            this.stream?.Dispose();
        }
    }
}".AssertReplace("Interlocked.Exchange(ref this.stream, new MemoryStream());", fixedStatement);

            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
        }
    }
}
