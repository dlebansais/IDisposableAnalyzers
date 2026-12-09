namespace IDisposableAnalyzers.Test.IDISP004DoNotIgnoreCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    // ReactiveUI 28 also declares DisposeWith() and DisposeWith(Action), which return a new SingleDisposable that owns the receiver.
    internal static class ReactiveUiDisposeWith
    {
        private static readonly CreationAnalyzer Analyzer = new();
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP004DoNotIgnoreCreated);

        [TestCase("↓File.OpenRead(string.Empty).DisposeWith();")]
        [TestCase("↓File.OpenRead(string.Empty).DisposeWith(() => { });")]
        [TestCase("_ = ↓File.OpenRead(string.Empty).DisposeWith();")]
        public static void WrapperIgnored(string statement)
        {
            var code = """
                namespace N;

                using System.IO;
                using ReactiveUI.Primitives;

                public static class C
                {
                    public static void M()
                    {
                        ↓File.OpenRead(string.Empty).DisposeWith();
                    }
                }
                """.AssertReplace("↓File.OpenRead(string.Empty).DisposeWith();", statement);

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }
    }
}
