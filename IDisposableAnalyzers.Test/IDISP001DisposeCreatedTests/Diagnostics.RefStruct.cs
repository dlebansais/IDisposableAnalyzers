namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    internal static class RefStruct
    {
        private static readonly LocalDeclarationAnalyzer Analyzer = new();
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP001DisposeCreated);

        private const string PatternRefStruct = """
            namespace N;

            public ref struct P
            {
                public void Dispose()
                {
                }
            }
            """;

        [Test]
        public static void LockEnterScopeNotDisposed()
        {
            var code = """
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

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }

        [Test]
        public static void RefStructWithPatternDisposeNotDisposed()
        {
            var code = """
                #pragma warning disable CS0219
                namespace N;

                public static class C
                {
                    public static void M()
                    {
                        ↓var p = new P();
                    }
                }
                """;

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, PatternRefStruct, code);
        }

        [Test]
        public static void LockEnterScopeDisposedInOneBranch()
        {
            var code = """
                namespace N;

                using System.Threading;

                public sealed class C
                {
                    private readonly Lock gate = new();
                    private int count;

                    public void M(bool b)
                    {
                        ↓var scope = this.gate.EnterScope();
                        this.count++;
                        if (b)
                        {
                            scope.Dispose();
                        }
                    }
                }
                """;

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }
    }
}
