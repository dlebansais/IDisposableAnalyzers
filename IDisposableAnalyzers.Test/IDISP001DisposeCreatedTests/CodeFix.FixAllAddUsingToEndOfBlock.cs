namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using Microsoft.CodeAnalysis;
using NUnit.Framework;

internal static partial class CodeFix
{
    internal static class FixAllAddUsingToEndOfBlock
    {
        private static readonly LocalDeclarationAnalyzer Analyzer = new();
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP001DisposeCreated);
        private static readonly AddUsingFix Fix = new();
        private static readonly Settings ConsoleApplication = Settings.Default.WithCompilationOptions(x => x.WithOutputKind(OutputKind.ConsoleApplication));

        [Test]
        public static void TwoTopLevelLocals()
        {
            var before = """
                using System;
                using System.IO;

                ↓var a = File.OpenRead("a");
                ↓var b = File.OpenRead("b");
                Console.WriteLine(a.Length + b.Length);
                """;

            var after = """
                using System;
                using System.IO;

                using (var a = File.OpenRead("a"))
                {
                    using (var b = File.OpenRead("b"))
                    {
                        Console.WriteLine(a.Length + b.Length);
                    }
                }
                """;

            RoslynAssert.FixAll(Analyzer, Fix, ExpectedDiagnostic, before, after, fixTitle: "Add using to end of block.", settings: ConsoleApplication);
        }

        [Test]
        public static void TwoLocalsInMethod()
        {
            var before = """
                namespace N
                {
                    using System;
                    using System.IO;

                    public static class C
                    {
                        public static void M()
                        {
                            ↓var a = File.OpenRead("a");
                            ↓var b = File.OpenRead("b");
                            Console.WriteLine(a.Length + b.Length);
                        }
                    }
                }
                """;

            var after = """
                namespace N
                {
                    using System;
                    using System.IO;

                    public static class C
                    {
                        public static void M()
                        {
                            using (var a = File.OpenRead("a"))
                            {
                                using (var b = File.OpenRead("b"))
                                {
                                    Console.WriteLine(a.Length + b.Length);
                                }
                            }
                        }
                    }
                }
                """;

            RoslynAssert.FixAll(Analyzer, Fix, ExpectedDiagnostic, before, after, fixTitle: "Add using to end of block.");
        }
    }
}
