namespace IDisposableAnalyzers.Test.IDISP006ImplementIDisposableTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class CodeFix
{
    internal static class Tuple
    {
        private static readonly FieldAndPropertyDeclarationAnalyzer Analyzer = new();

        [Test]
        public static void ValueTupleField()
        {
            var before = @"
namespace N
{
    using System.IO;

    public class C
    {
        ↓private readonly (FileStream, int) pair = (File.OpenRead(string.Empty), 1);

        public object Pair => this.pair;
    }
}";

            var after = @"
namespace N
{
    using System;
    using System.IO;

    public sealed class C : IDisposable
    {
        private readonly (FileStream, int) pair = (File.OpenRead(string.Empty), 1);
        private bool disposed;

        public object Pair => this.pair;

        public void Dispose()
        {
            if (this.disposed)
            {
                return;
            }

            this.disposed = true;
        }

        private void ThrowIfDisposed()
        {
            if (this.disposed)
            {
                throw new ObjectDisposedException(this.GetType().FullName);
            }
        }
    }
}";

            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after, "Implement IDisposable and make class sealed.");
        }
    }
}
