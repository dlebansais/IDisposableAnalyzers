namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using Microsoft.CodeAnalysis;
using NUnit.Framework;

internal static partial class CodeFix
{
    internal static class TopLevelStatements
    {
        private static readonly LocalDeclarationAnalyzer Analyzer = new();
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP001DisposeCreated);
        private static readonly AddUsingFix Fix = new();
        private static readonly Settings ConsoleApplication = Settings.Default.WithCompilationOptions(x => x.WithOutputKind(OutputKind.ConsoleApplication));

        [Test]
        public static void UsingDeclaration()
        {
            var before = """
                using System;
                using System.IO;

                ↓var stream = File.OpenRead(string.Empty);
                Console.WriteLine(stream.Length);
                """;

            var after = """
                using System;
                using System.IO;

                using var stream = File.OpenRead(string.Empty);
                Console.WriteLine(stream.Length);
                """;

            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after, fixTitle: "using", settings: ConsoleApplication);
            RoslynAssert.FixAll(Analyzer, Fix, ExpectedDiagnostic, before, after, fixTitle: "using", settings: ConsoleApplication);
        }

        [Test]
        public static void UsingDeclarationAfterStatement()
        {
            var before = """
                using System.IO;

                System.Console.WriteLine("start");
                ↓var stream = File.OpenRead("a.txt");
                System.Console.WriteLine(stream.Length);
                """;

            var after = """
                using System.IO;

                System.Console.WriteLine("start");
                using var stream = File.OpenRead("a.txt");
                System.Console.WriteLine(stream.Length);
                """;

            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after, fixTitle: "using", settings: ConsoleApplication);
        }
    }
}
