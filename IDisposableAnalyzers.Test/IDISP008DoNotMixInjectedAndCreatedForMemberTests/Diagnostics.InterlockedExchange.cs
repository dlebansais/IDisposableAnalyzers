namespace IDisposableAnalyzers.Test.IDISP008DoNotMixInjectedAndCreatedForMemberTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    internal static class InterlockedExchange
    {
        private static readonly FieldAndPropertyDeclarationAnalyzer Analyzer = new();

        [TestCase("Interlocked.Exchange(ref this.stream, new MemoryStream())?.Dispose();")]
        [TestCase("Interlocked.CompareExchange(ref this.stream, new MemoryStream(), null);")]
        public static void FieldInjectedAndCreated(string statement)
        {
            var code = @"
namespace N
{
    using System;
    using System.IO;
    using System.Threading;

    public sealed class C : IDisposable
    {
        ↓private Stream? stream;

        public C(Stream stream)
        {
            this.stream = stream;
        }

        public void Reset()
        {
            Interlocked.Exchange(ref this.stream, new MemoryStream())?.Dispose();
        }

        public void Dispose()
        {
            this.stream?.Dispose();
        }
    }
}".AssertReplace("Interlocked.Exchange(ref this.stream, new MemoryStream())?.Dispose();", statement);

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }
    }
}
