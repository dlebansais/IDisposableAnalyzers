namespace IDisposableAnalyzers.Test.IDISP004DoNotIgnoreCreatedTests;

using Gu.Roslyn.Asserts;
using Microsoft.CodeAnalysis;
using NUnit.Framework;

internal static partial class CodeFix
{
    internal static class FixAllAddUsingToEndOfBlock
    {
        private static readonly AddUsingFix Fix = new();
        private static readonly Settings ConsoleApplication = Settings.Default.WithCompilationOptions(x => x.WithOutputKind(OutputKind.ConsoleApplication));

        [Test]
        public static void TwoTopLevelCreations()
        {
            var before = """
                using System.IO;

                ↓new MemoryStream();
                ↓new MemoryStream();
                System.Console.WriteLine("done");
                """;

            var after = """
                using System.IO;

                using (new MemoryStream())
                {
                    using (new MemoryStream())
                    {
                        System.Console.WriteLine("done");
                    }
                }
                """;

            RoslynAssert.FixAll(Analyzer, Fix, ExpectedDiagnostic, before, after, settings: ConsoleApplication);
        }

        [Test]
        public static void TwoCreationsInMethod()
        {
            var before = """
                namespace N
                {
                    using System.IO;

                    public static class C
                    {
                        public static void M()
                        {
                            ↓new MemoryStream();
                            ↓new MemoryStream();
                            System.Console.WriteLine("done");
                        }
                    }
                }
                """;

            var after = """
                namespace N
                {
                    using System.IO;

                    public static class C
                    {
                        public static void M()
                        {
                            using (new MemoryStream())
                            {
                                using (new MemoryStream())
                                {
                                    System.Console.WriteLine("done");
                                }
                            }
                        }
                    }
                }
                """;

            RoslynAssert.FixAll(Analyzer, Fix, ExpectedDiagnostic, before, after);
        }
    }
}
