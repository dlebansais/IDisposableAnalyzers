namespace IDisposableAnalyzers.Test.IDISP002DisposeMemberTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid
{
    [Test]
    public static void RegistrationFieldDisposed()
    {
        var code = """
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

        RoslynAssert.Valid(Analyzer, code);
    }
}
