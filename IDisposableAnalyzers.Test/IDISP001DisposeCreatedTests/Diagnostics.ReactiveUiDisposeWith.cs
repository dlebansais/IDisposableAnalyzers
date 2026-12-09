namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    // ReactiveUI 28 also declares DisposeWith() and DisposeWith(Action), which return a new SingleDisposable that owns the receiver.
    internal static class ReactiveUiDisposeWith
    {
        private static readonly LocalDeclarationAnalyzer Analyzer = new();
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP001DisposeCreated);

        [TestCase("File.OpenRead(string.Empty).DisposeWith()")]
        [TestCase("File.OpenRead(string.Empty).DisposeWith(() => { })")]
        public static void WrapperNotDisposed(string expression)
        {
            var code = """
                namespace N;

                using System.IO;
                using ReactiveUI.Primitives;

                public static class C
                {
                    public static void M()
                    {
                        ↓var wrapper = File.OpenRead(string.Empty).DisposeWith();
                    }
                }
                """.AssertReplace("File.OpenRead(string.Empty).DisposeWith()", expression);

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }

        [TestCase("stream.DisposeWith()")]
        [TestCase("stream.DisposeWith(() => { })")]
        [TestCase("LinqExtensions.DisposeWith(stream)")]
        [TestCase("LinqExtensions.DisposeWith(stream, () => { })")]
        public static void WrapperOfLocalNotDisposed(string expression)
        {
            var code = """
                namespace N;

                using System.IO;
                using ReactiveUI.Primitives;

                public static class C
                {
                    public static void M()
                    {
                        var stream = File.OpenRead(string.Empty);
                        ↓var wrapper = stream.DisposeWith();
                    }
                }
                """.AssertReplace("stream.DisposeWith()", expression);

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }
    }
}
