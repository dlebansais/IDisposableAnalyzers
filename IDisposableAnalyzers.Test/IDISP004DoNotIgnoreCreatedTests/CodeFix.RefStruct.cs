namespace IDisposableAnalyzers.Test.IDISP004DoNotIgnoreCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class CodeFix
{
    internal static class RefStruct
    {
        private static readonly AddUsingFix Fix = new();

        [Test]
        public static void LockEnterScopeIgnored()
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
                        ↓this.gate.EnterScope();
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
                        using (this.gate.EnterScope())
                        {
                            this.count++;
                        }
                    }
                }
                """;

            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
        }
    }
}
