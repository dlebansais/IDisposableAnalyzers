namespace IDisposableAnalyzers.Test.IDISP004DoNotIgnoreCreatedTests;

using Gu.Roslyn.Asserts;
using Microsoft.CodeAnalysis;
using NUnit.Framework;

internal static partial class CodeFix
{
    internal static class TopLevelStatements
    {
        private static readonly AddUsingFix Fix = new();
        private static readonly Settings ConsoleApplication = Settings.Default.WithCompilationOptions(x => x.WithOutputKind(OutputKind.ConsoleApplication));

        [Test]
        public static void AddUsingForObjectCreation()
        {
            var before = """
                using System.IO;

                ↓new MemoryStream();
                System.Console.WriteLine("done");
                """;

            var after = """
                using System.IO;

                using (new MemoryStream())
                {
                    System.Console.WriteLine("done");
                }
                """;

            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after, settings: ConsoleApplication);
            RoslynAssert.FixAll(Analyzer, Fix, ExpectedDiagnostic, before, after, settings: ConsoleApplication);
        }

        [Test]
        public static void AddUsingForInvocation()
        {
            var before = """
                using System.IO;

                System.Console.WriteLine("start");
                ↓File.OpenRead("a.txt");
                System.Console.WriteLine("done");
                """;

            var after = """
                using System.IO;

                System.Console.WriteLine("start");

                using (File.OpenRead("a.txt"))
                {
                    System.Console.WriteLine("done");
                }
                """;

            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after, settings: ConsoleApplication);
        }
    }
}
