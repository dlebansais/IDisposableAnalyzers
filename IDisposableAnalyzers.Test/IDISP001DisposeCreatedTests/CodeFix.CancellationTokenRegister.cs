namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class CodeFix
{
    internal static class CancellationTokenRegister
    {
        private static readonly LocalDeclarationAnalyzer Analyzer = new();
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP001DisposeCreated);
        private static readonly AddUsingFix Fix = new();

        [Test]
        public static void AddUsingDeclaration()
        {
            var before = """
                namespace N;

                using System.Threading;

                public static class C
                {
                    public static void M(CancellationToken token)
                    {
                        ↓var r = token.Register(() => { });
                    }
                }
                """;

            var after = """
                namespace N;

                using System.Threading;

                public static class C
                {
                    public static void M(CancellationToken token)
                    {
                        using var r = token.Register(() => { });
                    }
                }
                """;

            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after, fixTitle: "using");
        }
    }
}
