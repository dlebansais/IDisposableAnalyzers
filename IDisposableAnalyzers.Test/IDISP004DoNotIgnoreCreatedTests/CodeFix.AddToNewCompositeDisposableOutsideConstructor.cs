namespace IDisposableAnalyzers.Test.IDISP004DoNotIgnoreCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class CodeFix
{
    internal static class AddToNewCompositeDisposableOutsideConstructor
    {
        private static readonly AddToCompositeDisposableFix Fix = new();

        // A new readonly field can be assigned only in an instance constructor, not in a method, an accessor, a static constructor, a lambda, an anonymous method or a local function.
        [TestCase("internal void M() { ↓File.OpenRead(string.Empty); }")]
        [TestCase("internal int P { get { ↓File.OpenRead(string.Empty); return 0; } }")]
        [TestCase("static C() { ↓File.OpenRead(string.Empty); }")]
        [TestCase("internal C() { Run(() => { ↓File.OpenRead(string.Empty); }); }")]
        [TestCase("internal C() { Run(delegate { ↓File.OpenRead(string.Empty); }); }")]
        [TestCase("internal C() { L(); void L() { ↓File.OpenRead(string.Empty); } }")]
        [TestCase("private Stream? stream; internal void M() { _ = ↓System.Threading.Interlocked.Exchange(ref this.stream, File.OpenRead(string.Empty)); }")]
        public static void WhenNotDirectlyInAnInstanceConstructor(string member)
        {
            var code = @"
namespace N
{
    using System;
    using System.IO;

    internal sealed class C
    {
        MEMBER

        private static void Run(Action action) => action();
    }
}".AssertReplace("MEMBER", member);

            RoslynAssert.NoFix(Analyzer, Fix, ExpectedDiagnostic, code);
        }
    }
}
