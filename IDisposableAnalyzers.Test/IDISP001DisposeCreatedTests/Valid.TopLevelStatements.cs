namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using Microsoft.CodeAnalysis;
using NUnit.Framework;

internal static partial class Valid
{
    internal static class TopLevelStatements
    {
        private static readonly LocalDeclarationAnalyzer Analyzer = new();
        private static readonly Settings ConsoleApplication = Settings.Default.WithCompilationOptions(x => x.WithOutputKind(OutputKind.ConsoleApplication));

        [TestCase("if (args.Length > 0) { stream.Dispose(); } else { stream.Dispose(); }")]
        [TestCase("if (args.Length > 0) { stream.Dispose(); return; } stream.Dispose();")]
        [TestCase("if (stream != null) { stream.Dispose(); }")]
        [TestCase("stream.Dispose();")]
        public static void Disposed(string statement)
        {
            var code = """
                using System.IO;

                var stream = File.OpenRead("a.txt");
                stream.Dispose();

                System.Console.WriteLine(args.Length);
                """.AssertReplace("stream.Dispose();", statement);

            RoslynAssert.Valid(Analyzer, code, settings: ConsoleApplication);
        }
    }
}
