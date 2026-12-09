namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class CodeFix
{
    internal static class RefStruct
    {
        private static readonly LocalDeclarationAnalyzer Analyzer = new();
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP001DisposeCreated);
        private static readonly AddUsingFix Fix = new();

        [Test]
        public static void LockEnterScope()
        {
            var before = """
                namespace N;

                using System.Threading;

                public sealed class C
                {
                    private readonly Lock gate = new();
                    private int count;

                    public void M()
                    {
                        ↓var scope = this.gate.EnterScope();
                        this.count++;
                    }
                }
                """;

            var after = """
                namespace N;

                using System.Threading;

                public sealed class C
                {
                    private readonly Lock gate = new();
                    private int count;

                    public void M()
                    {
                        using var scope = this.gate.EnterScope();
                        this.count++;
                    }
                }
                """;

            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after, fixTitle: "using");
        }
    }
}
