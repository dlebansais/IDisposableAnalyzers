namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    internal static class ValueTupleCreate
    {
        private static readonly LocalDeclarationAnalyzer Analyzer = new();
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP001DisposeCreated);

        [TestCase("System.ValueTuple.Create(File.OpenRead(string.Empty), 1)")]
        [TestCase("System.ValueTuple.Create(1, File.OpenRead(string.Empty))")]
        public static void NeverDisposed(string expression)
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
                            ↓var pair = System.ValueTuple.Create(File.OpenRead(string.Empty), 1);
                            Console.WriteLine(pair.Item2);
                        }
                    }
                }
                """.AssertReplace("System.ValueTuple.Create(File.OpenRead(string.Empty), 1)", expression);
            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }
    }
}
