namespace IDisposableAnalyzers.Test.IDISP021DisposeTrueTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static class Valid
{
    private static readonly DisposeMethodAnalyzer Analyzer = new();

    [Test]
    public static void SealedWithFinalizer()
    {
        var code = @"
namespace N
{
    using System;

    public sealed class C : IDisposable
    {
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

        void Dispose(bool disposing)
        {
            if (!this.isDisposed)
            {
                this.isDisposed = true;
            }
        }
    }
}";
        RoslynAssert.Valid(Analyzer, code);
    }

    [Test]
    public static void Abstract()
    {
        var code = @"
namespace N
{
    using System;

    public abstract class C : IDisposable
    {
        public abstract void Dispose();
    }
}";
        RoslynAssert.Valid(Analyzer, code);
    }

    [Test]
    public static void ProtectedAbstract()
    {
        var code = @"
namespace N
{
    using System;

    public abstract class C : IDisposable
    {
        public void Dispose()
        {
            this.Dispose(disposing: true);
            GC.SuppressFinalize(this);
        }

        protected abstract void Dispose(bool disposing);
    }
}";
        RoslynAssert.Valid(Analyzer, code);
    }

    [Test]
    public static void TimerDisposeWaitHandle()
    {
        var code = @"
namespace N
{
    using System;
    using System.Threading;

    public sealed class C : IDisposable
    {
        private readonly Timer timer = new Timer(_ => { });

        public void Dispose()
        {
            using var done = new ManualResetEvent(false);
            this.timer.Dispose(done);
            done.WaitOne();
        }
    }
}";
        RoslynAssert.Valid(Analyzer, code);
    }
}
