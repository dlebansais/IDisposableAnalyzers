namespace IDisposableAnalyzers.Test.IDISP004DoNotIgnoreCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    internal static class RefStruct
    {
        private static readonly CreationAnalyzer Analyzer = new();
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP004DoNotIgnoreCreated);

        private const string MyLock = """
            namespace N;

            public sealed class MyLock
            {
                public Scope EnterScope() => new Scope();

                public ref struct Scope
                {
                    public void Dispose()
                    {
                    }
                }
            }
            """;

        [Test]
        public static void LockEnterScopeIgnored()
        {
            var code = """
                namespace N;

                using System.Threading;

                public sealed class C
                {
                    private readonly Lock gate = new();

                    public void M()
                    {
                        ↓this.gate.EnterScope();
                    }
                }
                """;

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }

        [Test]
        public static void RefStructWithPatternDisposeIgnored()
        {
            var code = """
                namespace N;

                public sealed class C
                {
                    private readonly MyLock gate = new();

                    public void M()
                    {
                        ↓this.gate.EnterScope();
                    }
                }
                """;

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, MyLock, code);
        }
    }
}
