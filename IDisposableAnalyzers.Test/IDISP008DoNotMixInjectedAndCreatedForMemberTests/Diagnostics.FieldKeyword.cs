namespace IDisposableAnalyzers.Test.IDISP008DoNotMixInjectedAndCreatedForMemberTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    internal static class FieldKeyword
    {
        private static readonly FieldAndPropertyDeclarationAnalyzer Analyzer = new();

        [TestCase("public Stream Stream { get => field; } = File.OpenRead(string.Empty);")]
        [TestCase("public Stream Stream { get => field; private set => field = value; } = File.OpenRead(string.Empty);")]
        public static void InjectedAndCreated(string declaration)
        {
            var code = """
                namespace N
                {
                    using System.IO;

                    public sealed class C
                    {
                        public C(Stream stream)
                        {
                            this.Stream = stream;
                        }

                        ↓public Stream Stream { get => field; } = File.OpenRead(string.Empty);
                    }
                }
                """.AssertReplace("public Stream Stream { get => field; } = File.OpenRead(string.Empty);", declaration);
            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }

        [Test]
        public static void PublicSetterAndCreated()
        {
            var code = """
                namespace N
                {
                    using System.IO;

                    public sealed class C
                    {
                        ↓public Stream Stream { get => field; set => field = value; } = File.OpenRead(string.Empty);
                    }
                }
                """;
            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }
    }
}
