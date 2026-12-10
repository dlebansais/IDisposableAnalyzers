namespace IDisposableAnalyzers.Test.IDISP017PreferUsingTests;

using Gu.Roslyn.Asserts;
using Microsoft.CodeAnalysis;
using NUnit.Framework;

internal static partial class CodeFix
{
    internal static class TopLevelStatements
    {
        private static readonly Settings ConsoleApplication = Settings.Default.WithCompilationOptions(x => x.WithOutputKind(OutputKind.ConsoleApplication));

        [Test]
        public static void DisposeAfterUse()
        {
            var code = """
                using System.IO;

                var stream = File.OpenRead("a.txt");
                System.Console.WriteLine(stream.Length);
                ↓stream.Dispose();
                """;

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code, settings: ConsoleApplication);
        }

        [Test]
        public static void NoFixForTopLevelStatements()
        {
            var code = """
                using System.IO;

                var stream = File.OpenRead("a.txt");
                System.Console.WriteLine(stream.Length);
                ↓stream.Dispose();
                System.Console.WriteLine("done");
                """;

            RoslynAssert.NoFix(Analyzer, Fix, ExpectedDiagnostic, code, settings: ConsoleApplication);
        }
    }
}
