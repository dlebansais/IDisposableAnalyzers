namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    internal static class CancellationTokenRegister
    {
        private static readonly LocalDeclarationAnalyzer Analyzer = new();
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP001DisposeCreated);

        [Test]
        public static void RegistrationOnParameter()
        {
            var code = """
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

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }

        [Test]
        public static void RegistrationOnFieldSource()
        {
            var code = """
                namespace N;

                using System;
                using System.Threading;

                public sealed class C : IDisposable
                {
                    private readonly CancellationTokenSource cts = new CancellationTokenSource();

                    public void M()
                    {
                        ↓var r = this.cts.Token.Register(() => { });
                    }

                    public void Dispose()
                    {
                        this.cts.Dispose();
                    }
                }
                """;

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }

        [Test]
        public static void RegistrationOnReturnedLocalSource()
        {
            var code = """
                namespace N;

                using System.Threading;

                public static class C
                {
                    public static CancellationTokenSource M()
                    {
                        var cts = new CancellationTokenSource();
                        ↓var r = cts.Token.Register(() => { });
                        return cts;
                    }
                }
                """;

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }
    }
}
