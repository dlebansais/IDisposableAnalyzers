namespace IDisposableAnalyzers.Test.IDISP016DoNotUseDisposedInstanceTests;

using Gu.Roslyn.Asserts;
using Microsoft.CodeAnalysis;
using NUnit.Framework;

internal static partial class Diagnostics
{
    internal static class TopLevelStatements
    {
        private static readonly DisposeCallAnalyzer Analyzer = new();
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP016DoNotUseDisposedInstance);
        private static readonly Settings ConsoleApplication = Settings.Default.WithCompilationOptions(x => x.WithOutputKind(OutputKind.ConsoleApplication));

        [TestCase("System.Console.WriteLine(stream.Length);")]
        [TestCase("var b = stream.ReadByte();")]
        [TestCase("if (stream.CanRead) { }")]
        public static void UsedAfterDispose(string use)
        {
            var code = """
                using System.IO;

                var stream = File.OpenRead("a.txt");
                ↓stream.Dispose();
                System.Console.WriteLine(stream.Length);
                """.AssertReplace("System.Console.WriteLine(stream.Length);", use);

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code, settings: ConsoleApplication);
        }

        [TestCase("{ System.Console.WriteLine(stream.Length); }")]
        [TestCase("if (args.Length > 0) { System.Console.WriteLine(stream.Length); }")]
        [TestCase("foreach (var arg in args) { System.Console.WriteLine(stream.Length); }")]
        [TestCase("try { System.Console.WriteLine(stream.Length); } finally { }")]
        public static void UsedAfterDisposeInNestedStatement(string use)
        {
            var code = """
                using System.IO;

                var stream = File.OpenRead("a.txt");
                ↓stream.Dispose();
                { System.Console.WriteLine(stream.Length); }
                """.AssertReplace("{ System.Console.WriteLine(stream.Length); }", use);

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code, settings: ConsoleApplication);
        }

        [TestCase("void Print() => System.Console.WriteLine(stream.Length);")]
        [TestCase("void Print() { System.Console.WriteLine(stream.Length); }")]
        public static void LocalFunctionCalledAfterDispose(string localFunction)
        {
            var code = """
                using System.IO;

                var stream = File.OpenRead("a.txt");
                ↓stream.Dispose();
                Print();

                void Print() => System.Console.WriteLine(stream.Length);
                """.AssertReplace("void Print() => System.Console.WriteLine(stream.Length);", localFunction);

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code, settings: ConsoleApplication);
        }

        [TestCase("System.Action a = Print; a();")]
        [TestCase("System.Threading.Tasks.Task.Run(Print).Wait();")]
        public static void LocalFunctionAsMethodGroupAfterDispose(string use)
        {
            var code = """
                using System.IO;

                var stream = File.OpenRead("a.txt");
                ↓stream.Dispose();
                System.Action a = Print; a();

                void Print() => System.Console.WriteLine(stream.Length);
                """.AssertReplace("System.Action a = Print; a();", use);

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code, settings: ConsoleApplication);
        }
    }
}
