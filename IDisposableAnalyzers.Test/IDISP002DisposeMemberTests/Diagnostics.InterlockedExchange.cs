namespace IDisposableAnalyzers.Test.IDISP002DisposeMemberTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    internal static class InterlockedExchange
    {
        private static readonly FieldAndPropertyDeclarationAnalyzer Analyzer = new();
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP002DisposeMember);

        [TestCase("Interlocked.Exchange(ref this.stream, new MemoryStream())?.Dispose();")]
        [TestCase("Interlocked.CompareExchange(ref this.stream, new MemoryStream(), null);")]
        public static void FieldAssignedInMethod(string statement)
        {
            var code = @"
namespace N
{
    using System;
    using System.IO;
    using System.Threading;

    public sealed class C : IDisposable
    {
        ↓private MemoryStream? stream;

        public void Reset()
        {
            Interlocked.Exchange(ref this.stream, new MemoryStream())?.Dispose();
        }

        public void Dispose()
        {
        }
    }
}".AssertReplace("Interlocked.Exchange(ref this.stream, new MemoryStream())?.Dispose();", statement);

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }
    }
}
