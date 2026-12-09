namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

// ReSharper disable once UnusedTypeParameter
internal static partial class Valid<T>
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

    [TestCase("stream.DisposeWith()")]
    [TestCase("stream.DisposeWith(() => { })")]
    [TestCase("LinqExtensions.DisposeWith(stream)")]
    [TestCase("LinqExtensions.DisposeWith(stream, () => { })")]
    public static void LocalOwnedByReactiveUiDisposeWithWrapper(string expression)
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
                    using var wrapper = stream.DisposeWith();
                }
            }
            """.AssertReplace("stream.DisposeWith()", expression);

        RoslynAssert.Valid(Analyzer, code);
    }
}
