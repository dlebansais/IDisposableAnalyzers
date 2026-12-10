namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    internal static class ImplicitConversion
    {
        private static readonly LocalDeclarationAnalyzer Analyzer = new();
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP001DisposeCreated);

        [TestCase("Handle h = 5;")]
        [TestCase("Handle h = i;")]
        [TestCase("Handle h = b ? 1 : 2;")]
        public static void ImplicitConversionCreates(string statement)
        {
            var code = """
                namespace N;

                using System;

                public sealed class Handle : IDisposable
                {
                    public static implicit operator Handle(int value) => new Handle();

                    public void Dispose()
                    {
                    }
                }

                public static class C
                {
                    public static void M(int i, bool b)
                    {
                        ↓Handle h = 5;
                    }
                }
                """.AssertReplace("Handle h = 5;", statement);

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }
    }
}
