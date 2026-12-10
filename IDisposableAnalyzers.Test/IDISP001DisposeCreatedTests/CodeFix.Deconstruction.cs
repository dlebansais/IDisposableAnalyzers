namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using Microsoft.CodeAnalysis;
using NUnit.Framework;

internal static partial class CodeFix
{
    internal static class Deconstruction
    {
        private static readonly AssignmentAnalyzer Analyzer = new();
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP001DisposeCreated);
        private static readonly AddUsingFix Fix = new();
        private static readonly Settings ConsoleApplication = Settings.Default.WithCompilationOptions(x => x.WithOutputKind(OutputKind.ConsoleApplication));

        [TestCase("var (a, ↓b) = (File.OpenRead(string.Empty), File.OpenRead(string.Empty));")]
        [TestCase("(var a, ↓var b) = (File.OpenRead(string.Empty), File.OpenRead(string.Empty));")]
        [TestCase("var (a, ↓b) = Create();")]
        [TestCase("Stream a; Stream b; (a, ↓b) = (File.OpenRead(string.Empty), File.OpenRead(string.Empty));")]
        public static void NoFix(string statement)
        {
            var code = """
                namespace N
                {
                    using System;
                    using System.IO;

                    public static class C
                    {
                        public static void M()
                        {
                            var (a, b) = (File.OpenRead(string.Empty), File.OpenRead(string.Empty));
                            Console.WriteLine(b.Length);
                            a.Dispose();
                        }

                        private static (Stream A, Stream B) Create() => (File.OpenRead(string.Empty), File.OpenRead(string.Empty));
                    }
                }
                """.AssertReplace("var (a, b) = (File.OpenRead(string.Empty), File.OpenRead(string.Empty));", statement);
            RoslynAssert.NoFix(Analyzer, Fix, ExpectedDiagnostic, code);
        }

        [Test]
        public static void NoFixWithOtherElement()
        {
            var code = """
                namespace N
                {
                    using System;
                    using System.IO;

                    public static class C
                    {
                        public static void M(string path)
                        {
                            var (↓a, b) = (File.OpenRead(path), 1);
                            Console.WriteLine(a.Length + b);
                        }
                    }
                }
                """;
            RoslynAssert.NoFix(Analyzer, Fix, ExpectedDiagnostic, code);
        }

        [Test]
        public static void NoFixInTopLevelStatements()
        {
            var code = """
                using System;
                using System.IO;

                var (a, ↓b) = (File.OpenRead(string.Empty), File.OpenRead(string.Empty));
                Console.WriteLine(b.Length);
                a.Dispose();
                """;
            RoslynAssert.NoFix(Analyzer, Fix, ExpectedDiagnostic, code, settings: ConsoleApplication);
        }
    }
}
