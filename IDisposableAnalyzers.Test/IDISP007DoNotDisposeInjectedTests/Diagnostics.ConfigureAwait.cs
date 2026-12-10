namespace IDisposableAnalyzers.Test.IDISP007DoNotDisposeInjectedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    internal static class ConfigureAwait
    {
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP007DoNotDisposeInjected);

        [TestCase("stream.ConfigureAwait(false)")]
        [TestCase("stream.ConfigureAwait(true)")]
        [TestCase("(stream).ConfigureAwait(false)")]
        public static void AwaitUsingStatementInjectedConfigureAwait(string expression)
        {
            var code = """
                namespace N;

                using System.IO;
                using System.Threading.Tasks;

                public static class C
                {
                    public static async Task M(Stream stream)
                    {
                        await using (↓stream.ConfigureAwait(false))
                        {
                            await stream.FlushAsync().ConfigureAwait(false);
                        }
                    }
                }
                """.AssertReplace("stream.ConfigureAwait(false)", expression);

            RoslynAssert.Diagnostics(new UsingStatementAnalyzer(), ExpectedDiagnostic, code);
        }

        [TestCase("stream.ConfigureAwait(false)")]
        [TestCase("stream.ConfigureAwait(true)")]
        public static void AwaitUsingDeclarationInjectedConfigureAwait(string expression)
        {
            var code = """
                namespace N;

                using System.IO;
                using System.Threading.Tasks;

                public static class C
                {
                    public static async Task M(Stream stream)
                    {
                        await using var configured = ↓stream.ConfigureAwait(false);
                        await stream.FlushAsync().ConfigureAwait(false);
                    }
                }
                """.AssertReplace("stream.ConfigureAwait(false)", expression);

            RoslynAssert.Diagnostics(new LocalDeclarationAnalyzer(), ExpectedDiagnostic, code);
        }

        [Test]
        public static void AwaitUsingStatementInjectedFieldConfigureAwait()
        {
            var code = """
                namespace N;

                using System.IO;
                using System.Threading.Tasks;

                public sealed class C
                {
                    private readonly Stream stream;

                    public C(Stream stream)
                    {
                        this.stream = stream;
                    }

                    public async Task M()
                    {
                        await using (↓this.stream.ConfigureAwait(false))
                        {
                            await this.stream.FlushAsync().ConfigureAwait(false);
                        }
                    }
                }
                """;

            RoslynAssert.Diagnostics(new UsingStatementAnalyzer(), ExpectedDiagnostic, code);
        }
    }
}
