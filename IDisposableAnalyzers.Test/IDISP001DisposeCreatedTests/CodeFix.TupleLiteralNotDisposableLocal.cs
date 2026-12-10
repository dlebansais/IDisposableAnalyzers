namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class CodeFix
{
    internal static class TupleLiteralNotDisposableLocal
    {
        private static readonly LocalDeclarationAnalyzer Analyzer = new();
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP001DisposeCreated);
        private static readonly AddUsingFix Fix = new();

        [TestCase("(Stream, int)?")]
        [TestCase("object")]
        public static void NoFix(string type)
        {
            var code = """
                namespace N
                {
                    using System;
                    using System.IO;

                    public static class C
                    {
                        public static void M(string file)
                        {
                            ↓(Stream, int)? pair = (File.OpenRead(file), 1);
                            Console.WriteLine(pair.GetHashCode());
                        }
                    }
                }
                """.AssertReplace("(Stream, int)?", type);
            RoslynAssert.NoFix(Analyzer, Fix, ExpectedDiagnostic, code);
        }
    }
}
