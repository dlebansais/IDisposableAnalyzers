namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using Microsoft.CodeAnalysis;
using NUnit.Framework;

internal static partial class Diagnostics
{
    internal static class TopLevelStatements
    {
        private static readonly LocalDeclarationAnalyzer Analyzer = new();
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP001DisposeCreated);
        private static readonly Settings ConsoleApplication = Settings.Default.WithCompilationOptions(x => x.WithOutputKind(OutputKind.ConsoleApplication));

        [TestCase("if (args.Length > 0) { stream.Dispose(); }")]
        [TestCase("if (args.Length > 0) { } else { stream.Dispose(); }")]
        public static void DisposedOnOneBranch(string statement)
        {
            var code = """
                using System.IO;

                ↓var stream = File.OpenRead("a.txt");
                if (args.Length > 0) { stream.Dispose(); }

                System.Console.WriteLine(args.Length);
                """.AssertReplace("if (args.Length > 0) { stream.Dispose(); }", statement);

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code, settings: ConsoleApplication);
        }
    }
}
