namespace IDisposableAnalyzers.Test.IDISP004DoNotIgnoreCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid
{
    // ReactiveUI 28 also declares DisposeWith() and DisposeWith(Action), which return a new SingleDisposable that owns the receiver.
    [TestCase("File.OpenRead(string.Empty).DisposeWith()")]
    [TestCase("File.OpenRead(string.Empty).DisposeWith(() => { })")]
    public static void WrapperFromReactiveUiDisposeWithDisposed(string expression)
    {
        var code = """
            namespace N;

            using System.IO;
            using ReactiveUI.Primitives;

            public static class C
            {
                public static void M()
                {
                    using var wrapper = File.OpenRead(string.Empty).DisposeWith();
                }
            }
            """.AssertReplace("File.OpenRead(string.Empty).DisposeWith()", expression);

        RoslynAssert.Valid(Analyzer, code);
    }
}
