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

        [Test]
        public static void AddUsingToEndOfTopLevelStatements()
        {
            var before = """
                using System.IO;

                System.Console.WriteLine("start");
                ↓var stream = File.OpenRead("a.txt");
                System.Console.WriteLine(stream.Length);
                System.Console.WriteLine("done");
                """;

            var after = """
                using System.IO;

                System.Console.WriteLine("start");

                using (var stream = File.OpenRead("a.txt"))
                {
                    System.Console.WriteLine(stream.Length);
                    System.Console.WriteLine("done");
                }
                """;

            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after, fixTitle: "Add using to end of block.", settings: ConsoleApplication);
            RoslynAssert.FixAll(Analyzer, Fix, ExpectedDiagnostic, before, after, fixTitle: "Add using to end of block.", settings: ConsoleApplication);
        }

        [Test]
        public static void AddUsingToEndOfTopLevelStatementsBeforeType()
        {
            var before = """
                using System.IO;

                ↓var stream = File.OpenRead("a.txt");
                System.Console.WriteLine(stream.Length);

                internal static class C
                {
                }
                """;

            var after = """
                using System.IO;

                using (var stream = File.OpenRead("a.txt"))
                {
                    System.Console.WriteLine(stream.Length);
                }

                internal static class C
                {
                }
                """;

            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after, fixTitle: "Add using to end of block.", settings: ConsoleApplication);
        }

        [Test]
        public static void AddUsingToEndOfTopLevelStatementsKeepsUsedLocalFunctionOutside()
        {
            var before = """
                using System.IO;

                Write("start");
                ↓var stream = File.OpenRead("a.txt");
                Write(stream.Length.ToString(System.Globalization.CultureInfo.InvariantCulture));

                static void Write(string text) => System.Console.WriteLine(text);
                """;

            var after = """
                using System.IO;

                Write("start");

                using (var stream = File.OpenRead("a.txt"))
                {
                    Write(stream.Length.ToString(System.Globalization.CultureInfo.InvariantCulture));
                }

                static void Write(string text) => System.Console.WriteLine(text);
                """;

            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after, fixTitle: "Add using to end of block.", settings: ConsoleApplication);
        }
    }
}
