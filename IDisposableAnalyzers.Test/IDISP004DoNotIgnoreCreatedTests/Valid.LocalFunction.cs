namespace IDisposableAnalyzers.Test.IDISP004DoNotIgnoreCreatedTests;

using Gu.Roslyn.Asserts;
using Microsoft.CodeAnalysis;
using NUnit.Framework;

internal static partial class Valid
{
    internal static class LocalFunction
    {
        private static readonly Settings ConsoleApplication = Settings.Default.WithCompilationOptions(x => x.WithOutputKind(OutputKind.ConsoleApplication));

        [Test]
        public static void TopLevelPassedToLocalFunctionThatDisposes()
        {
            var code = """
                using System.IO;

                Consume(File.OpenRead("a.txt"));

                static void Consume(Stream stream)
                {
                    using (stream)
                    {
                        System.Console.WriteLine(stream.Length);
                    }
                }
                """;

            RoslynAssert.Valid(Analyzer, code, settings: ConsoleApplication);
        }

        [Test]
        public static void PassedToLocalFunctionThatDisposes()
        {
            var code = """
                namespace N
                {
                    using System.IO;

                    public static class C
                    {
                        public static void M()
                        {
                            Consume(File.OpenRead("a.txt"));

                            static void Consume(Stream stream)
                            {
                                using (stream)
                                {
                                    System.Console.WriteLine(stream.Length);
                                }
                            }
                        }
                    }
                }
                """;

            RoslynAssert.Valid(Analyzer, code);
        }

        [Test]
        public static void TopLevelPassedToLocalFunctionThatStoresInCapturedLocal()
        {
            var code = """
                using System.IO;

                Stream? current = null;
                Set(File.OpenRead("a.txt"));
                current?.Dispose();

                void Set(Stream s) => current = s;
                """;

            RoslynAssert.Valid(Analyzer, code, settings: ConsoleApplication);
        }

        [Test]
        public static void TopLevelPassedToLocalFunctionThatWraps()
        {
            var code = """
                using System.IO;

                using var stream = Open();

                static Stream Open() => Wrap(File.OpenRead("a.txt"));
                static Stream Wrap(Stream s) => new BufferedStream(s);
                """;

            RoslynAssert.Valid(Analyzer, code, settings: ConsoleApplication);
        }
    }
}
