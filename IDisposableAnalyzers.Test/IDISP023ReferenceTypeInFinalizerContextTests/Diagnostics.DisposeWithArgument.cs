namespace IDisposableAnalyzers.Test.IDISP023ReferenceTypeInFinalizerContextTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    internal static class DisposeWithArgument
    {
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP023ReferenceTypeInFinalizerContext);

        [TestCase("this.↓timer.Dispose(this.↓done)")]
        [TestCase("↓timer.Dispose(↓done)")]
        [TestCase("this.↓timer?.Dispose(this.↓done)")]
        public static void InDisposeBoolOutsideIfDisposing(string expression)
        {
            var code = @"
namespace N
{
    using System;
    using System.Threading;

    public class C : IDisposable
    {
        private readonly Timer timer = new Timer(_ => { });
        private readonly ManualResetEvent done = new ManualResetEvent(false);

        private bool isDisposed = false;

        ~C()
        {
            this.Dispose(false);
        }

        public void Dispose()
        {
            this.Dispose(true);
            GC.SuppressFinalize(this);
        }

        protected virtual void Dispose(bool disposing)
        {
            if (!this.isDisposed)
            {
                this.isDisposed = true;
                if (disposing)
                {
                }

                this.↓timer.Dispose(this.↓done);
            }
        }
    }
}".AssertReplace("this.↓timer.Dispose(this.↓done)", expression);

            RoslynAssert.Diagnostics(new DisposeMethodAnalyzer(), ExpectedDiagnostic, code);
        }

        [TestCase("this.↓timer.Dispose(this.↓done)")]
        [TestCase("↓timer.Dispose(↓done)")]
        [TestCase("this.↓timer?.Dispose(this.↓done)")]
        public static void InFinalizer(string expression)
        {
            var code = @"
namespace N
{
    using System.Threading;

    public class C
    {
        private readonly Timer timer = new Timer(_ => { });
        private readonly ManualResetEvent done = new ManualResetEvent(false);

        ~C()
        {
            this.↓timer.Dispose(this.↓done);
        }
    }
}".AssertReplace("this.↓timer.Dispose(this.↓done)", expression);

            RoslynAssert.Diagnostics(new FinalizerAnalyzer(), ExpectedDiagnostic, code);
        }
    }
}
