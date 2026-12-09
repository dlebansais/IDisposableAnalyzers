namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid<T>
{
    private const string FluentBlockExtensions = """
        namespace N
        {
            using System.IO;

            public static class E
            {
                extension(Stream stream)
                {
                    public Stream Fluent() => stream;
                }
            }
        }
        """;

    private const string FluentClassicExtensions = """
        namespace N
        {
            using System.IO;

            public static class E
            {
                public static Stream Fluent(this Stream stream) => stream;
            }
        }
        """;

    [TestCase(FluentBlockExtensions)]
    [TestCase(FluentClassicExtensions)]
    public static void UsingLocalFromExtensionThatReturnsCreatedReceiver(string extensions)
    {
        var code = """
            namespace N
            {
                using System.IO;

                public static class C
                {
                    public static void M()
                    {
                        using var stream = new MemoryStream().Fluent();
                    }
                }
            }
            """;

        RoslynAssert.Valid(Analyzer, extensions, code);
    }

    [TestCase(FluentBlockExtensions)]
    [TestCase(FluentClassicExtensions)]
    public static void LocalFromExtensionThatReturnsInjectedReceiver(string extensions)
    {
        var code = """
            namespace N
            {
                using System.IO;

                public static class C
                {
                    public static void M(Stream injected)
                    {
                        var stream = injected.Fluent();
                    }
                }
            }
            """;

        RoslynAssert.Valid(Analyzer, extensions, code);
    }

    [TestCase(FluentBlockExtensions)]
    [TestCase(FluentClassicExtensions)]
    public static void LocalFromExtensionThatReturnsCreatedReceiverDisposed(string extensions)
    {
        var code = """
            namespace N
            {
                using System.IO;

                public static class C
                {
                    public static void M()
                    {
                        var stream = new MemoryStream().Fluent();
                        stream.Dispose();
                    }
                }
            }
            """;

        RoslynAssert.Valid(Analyzer, extensions, code);
    }
}
