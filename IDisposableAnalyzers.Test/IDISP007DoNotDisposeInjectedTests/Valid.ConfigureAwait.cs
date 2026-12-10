namespace IDisposableAnalyzers.Test.IDISP007DoNotDisposeInjectedTests;

using Gu.Roslyn.Asserts;
using Microsoft.CodeAnalysis.Diagnostics;
using NUnit.Framework;

internal static partial class Valid<T>
    where T : DiagnosticAnalyzer, new()
{
    [TestCase("await using (stream.ConfigureAwait(false))")]
    [TestCase("await using (var configured = stream.ConfigureAwait(false))")]
    public static void AwaitUsingCreatedConfigureAwait(string statement)
    {
        var code = """
            namespace N;

            using System.IO;
            using System.Threading.Tasks;

            public static class C
            {
                public static async Task M()
                {
                    var stream = new MemoryStream();
                    await using (stream.ConfigureAwait(false))
                    {
                        await Task.Yield();
                    }
                }
            }
            """.AssertReplace("await using (stream.ConfigureAwait(false))", statement);

        RoslynAssert.Valid(Analyzer, code);
    }

    [Test]
    public static void AwaitUsingNewConfigureAwait()
    {
        var code = """
            namespace N;

            using System.IO;
            using System.Threading.Tasks;

            public static class C
            {
                public static async Task M()
                {
                    await using (new MemoryStream().ConfigureAwait(false))
                    {
                        await Task.Yield();
                    }
                }
            }
            """;

        RoslynAssert.Valid(Analyzer, code);
    }

    [Test]
    public static void AwaitUsingDeclarationCreatedConfigureAwait()
    {
        var code = """
            namespace N;

            using System.IO;
            using System.Threading.Tasks;

            public static class C
            {
                public static async Task M()
                {
                    var stream = new MemoryStream();
                    await using var configured = stream.ConfigureAwait(false);
                    await stream.FlushAsync().ConfigureAwait(false);
                }
            }
            """;

        RoslynAssert.Valid(Analyzer, code);
    }
}
