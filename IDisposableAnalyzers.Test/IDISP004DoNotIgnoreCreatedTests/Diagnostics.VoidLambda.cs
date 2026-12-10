namespace IDisposableAnalyzers.Test.IDISP004DoNotIgnoreCreatedTests;

using Gu.Roslyn.Asserts;
using Microsoft.CodeAnalysis;
using NUnit.Framework;

internal static partial class Diagnostics
{
    internal static class VoidLambda
    {
        private static readonly CreationAnalyzer Analyzer = new();
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP004DoNotIgnoreCreated);

        [TestCase("public static Action M(string path) => () => ↓File.OpenRead(path);")]
        [TestCase("public static Action<string> M() => x => ↓File.OpenRead(x);")]
        [TestCase("public static Action<string> M() => delegate (string x) { ↓File.OpenRead(x); };")]
        [TestCase("public static void M(string path) { Action action = () => ↓File.OpenRead(path); action(); }")]
        [TestCase("public static void M(string path) => Invoke(() => ↓new StreamReader(path));")]
        [TestCase("public static void M(string path) { Run(() => ↓File.OpenRead(path)); static void Run(Action action) => action(); }")]
        [TestCase("public static void M(string path) { Run(() => ↓File.OpenRead(path)); void Run(Action action) => action(); }")]
        public static void ExpressionLambdaConvertedToVoidDelegate(string member)
        {
            var code = """
                namespace N
                {
                    using System;
                    using System.IO;

                    public static class C
                    {
                        public static Action M(string path) => () => ↓File.OpenRead(path);

                        private static void Invoke(Action action) => action();
                    }
                }
                """.AssertReplace("public static Action M(string path) => () => ↓File.OpenRead(path);", member);

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }

        [TestCase("static void Run(Action action) => action();")]
        [TestCase("void Run(Action action) => action();")]
        public static void ExpressionLambdaPassedToLocalFunctionInTopLevelStatements(string localFunction)
        {
            var code = """
                using System;
                using System.IO;

                Run(() => ↓File.OpenRead("a.txt"));

                static void Run(Action action) => action();
                """.AssertReplace("static void Run(Action action) => action();", localFunction);

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code, settings: Settings.Default.WithCompilationOptions(x => x.WithOutputKind(OutputKind.ConsoleApplication)));
        }
    }
}
