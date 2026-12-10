namespace IDisposableAnalyzers.Test.IDISP003DisposeBeforeReassigningTests;

using Gu.Roslyn.Asserts;
using Microsoft.CodeAnalysis;
using NUnit.Framework;

internal static partial class CodeFix
{
    internal static class TopLevelStatements
    {
        private static readonly Settings ConsoleApplication = Settings.Default.WithCompilationOptions(x => x.WithOutputKind(OutputKind.ConsoleApplication));

        [Test]
        public static void LocalAssignedTwice()
        {
            var before = """
                using System;
                using System.IO;

                var stream = File.OpenRead(string.Empty);
                ↓stream = File.OpenRead(string.Empty);
                stream.Dispose();
                """;

            var after = """
                using System;
                using System.IO;

                var stream = File.OpenRead(string.Empty);
                stream?.Dispose();
                stream = File.OpenRead(string.Empty);
                stream.Dispose();
                """;

            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after, settings: ConsoleApplication);
        }

        [Test]
        public static void LocalAssignedInExpressionBodiedLocalFunction()
        {
            var before = """
                using System;
                using System.IO;

                var stream = File.OpenRead("a");
                Console.WriteLine(stream.Length);
                Reset();
                stream.Dispose();

                void Reset() => ↓stream = File.OpenRead("b");
                """;

            var after = """
                using System;
                using System.IO;

                var stream = File.OpenRead("a");
                Console.WriteLine(stream.Length);
                Reset();
                stream.Dispose();

                void Reset()
                {
                    stream?.Dispose();
                    stream = File.OpenRead("b");
                }
                """;

            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after, settings: ConsoleApplication);
        }
    }
}
