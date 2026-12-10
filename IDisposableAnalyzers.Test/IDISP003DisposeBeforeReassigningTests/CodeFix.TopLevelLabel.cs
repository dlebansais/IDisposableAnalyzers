namespace IDisposableAnalyzers.Test.IDISP003DisposeBeforeReassigningTests;

using Gu.Roslyn.Asserts;
using Microsoft.CodeAnalysis;
using NUnit.Framework;

internal static partial class CodeFix
{
    internal static class TopLevelLabel
    {
        private static readonly Settings ConsoleApplication = Settings.Default.WithCompilationOptions(x => x.WithOutputKind(OutputKind.ConsoleApplication));

        [TestCase("again:", "if (args.Length == 0) goto again;")]
        [TestCase("first: again:", "if (args.Length == 0) goto again; else goto first;")]
        public static void AssignmentUnderLabel(string labels, string jump)
        {
            var before = """
                using System;
                using System.IO;

                var stream = File.OpenRead("a");
                Console.WriteLine(stream.Length);
                again:
                ↓stream = File.OpenRead("b");
                Console.WriteLine(stream.Length);
                if (args.Length == 0) goto again;
                """.AssertReplace("again:", labels)
                 .AssertReplace("if (args.Length == 0) goto again;", jump);

            var after = """
                using System;
                using System.IO;

                var stream = File.OpenRead("a");
                Console.WriteLine(stream.Length);
                again:
                stream?.Dispose();
                stream = File.OpenRead("b");
                Console.WriteLine(stream.Length);
                if (args.Length == 0) goto again;
                """.AssertReplace("again:", labels)
                 .AssertReplace("if (args.Length == 0) goto again;", jump);

            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after, settings: ConsoleApplication);
        }
    }
}
