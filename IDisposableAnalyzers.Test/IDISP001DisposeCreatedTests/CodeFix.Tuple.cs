namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class CodeFix
{
    internal static class Tuple
    {
        private static readonly LocalDeclarationAnalyzer Analyzer = new();
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP001DisposeCreated);
        private static readonly AddUsingFix Fix = new();

        [TestCase("(File.OpenRead(string.Empty), File.OpenRead(string.Empty))")]
        [TestCase("Tuple.Create(File.OpenRead(string.Empty), File.OpenRead(string.Empty))")]
        public static void NoFix(string expression)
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
                            ↓var pair = (File.OpenRead(string.Empty), File.OpenRead(string.Empty));
                            Console.WriteLine(pair.Item1.Length);
                        }
                    }
                }
                """.AssertReplace("(File.OpenRead(string.Empty), File.OpenRead(string.Empty))", expression);
            RoslynAssert.NoFix(Analyzer, Fix, ExpectedDiagnostic, code);
        }
    }
}
