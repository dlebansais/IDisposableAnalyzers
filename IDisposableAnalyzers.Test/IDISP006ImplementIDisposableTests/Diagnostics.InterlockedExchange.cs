namespace IDisposableAnalyzers.Test.IDISP006ImplementIDisposableTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    internal static class InterlockedExchange
    {
        [TestCase("Interlocked.Exchange(ref this.stream, new MemoryStream())?.Dispose();")]
        [TestCase("Interlocked.Exchange(ref stream, new MemoryStream())?.Dispose();")]
        [TestCase("Interlocked.Exchange(ref this.stream, new MemoryStream());")]
        [TestCase("Interlocked.CompareExchange(ref this.stream, new MemoryStream(), null);")]
        public static void FieldAssignedInMethod(string statement)
        {
            var code = @"
namespace N
{
    using System.IO;
    using System.Threading;

    public class C
    {
        ↓private MemoryStream? stream;

        public void Reset()
        {
            Interlocked.Exchange(ref this.stream, new MemoryStream())?.Dispose();
        }
    }
}".AssertReplace("Interlocked.Exchange(ref this.stream, new MemoryStream())?.Dispose();", statement);

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }

        [TestCase("Interlocked.Exchange(ref this.value, new MemoryStream());")]
        [TestCase("Interlocked.CompareExchange(ref this.value, new MemoryStream(), null);")]
        public static void ObjectFieldAssignedInMethod(string statement)
        {
            var code = @"
namespace N
{
    using System.IO;
    using System.Threading;

    public class C
    {
        ↓private object? value;

        public void Reset()
        {
            Interlocked.Exchange(ref this.value, new MemoryStream());
        }
    }
}".AssertReplace("Interlocked.Exchange(ref this.value, new MemoryStream());", statement);

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }
    }
}
