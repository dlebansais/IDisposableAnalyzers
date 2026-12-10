namespace IDisposableAnalyzers.Test.IDISP004DoNotIgnoreCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class CodeFix
{
    internal static class AddDiscardedToCompositeDisposable
    {
        private static readonly AddToCompositeDisposableFix Fix = new();

        // The assignment is not a valid collection initializer element, and the discarded value can be null, which CompositeDisposable.Add rejects.
        [TestCase("private Stream? stream; internal C(string path) { _ = ↓Interlocked.Exchange(ref this.stream, File.OpenRead(path)); }")]
        [TestCase("private readonly System.Reactive.Disposables.CompositeDisposable disposable; private Stream? stream; internal C(string path) { this.disposable = new System.Reactive.Disposables.CompositeDisposable(); _ = ↓Interlocked.Exchange(ref this.stream, File.OpenRead(path)); }")]
        [TestCase("private readonly System.Reactive.Disposables.CompositeDisposable disposable = new System.Reactive.Disposables.CompositeDisposable(); private Stream? stream; internal C(string path) { _ = ↓Interlocked.Exchange(ref this.stream, File.OpenRead(path)); }")]
        public static void WhenDiscarded(string members)
        {
            var code = @"
namespace N
{
    using System.IO;
    using System.Threading;

    internal sealed class C
    {
        MEMBERS
    }
}".AssertReplace("MEMBERS", members);

            RoslynAssert.NoFix(Analyzer, Fix, ExpectedDiagnostic, code);
        }
    }
}
