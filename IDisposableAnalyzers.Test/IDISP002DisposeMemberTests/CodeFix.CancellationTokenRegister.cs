namespace IDisposableAnalyzers.Test.IDISP002DisposeMemberTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class CodeFix
{
    internal static class CancellationTokenRegister
    {
        private static readonly FieldAndPropertyDeclarationAnalyzer Analyzer = new();
        private static readonly DisposeMemberFix Fix = new();
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP002DisposeMember);

        [Test]
        public static void RegistrationField()
        {
            var before = """
                namespace N;

                using System;
                using System.Threading;

                public sealed class C : IDisposable
                {
                    ↓private readonly CancellationTokenRegistration r;

                    public C(CancellationToken token)
                    {
                        this.r = token.Register(() => { });
                    }

                    public void Dispose()
                    {
                    }
                }
                """;

            var after = """
                namespace N;

                using System;
                using System.Threading;

                public sealed class C : IDisposable
                {
                    private readonly CancellationTokenRegistration r;

                    public C(CancellationToken token)
                    {
                        this.r = token.Register(() => { });
                    }

                    public void Dispose()
                    {
                        this.r.Dispose();
                    }
                }
                """;

            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
        }
    }
}
