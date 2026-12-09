namespace IDisposableAnalyzers.Test.IDISP006ImplementIDisposableTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static class Diagnostics
{
    private static readonly FieldAndPropertyDeclarationAnalyzer Analyzer = new();
    private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP006ImplementIDisposable);

    private const string Types = """
        namespace N;

        using System;
        using System.Threading.Tasks;

        public sealed class AsyncOnly : IAsyncDisposable
        {
            public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        }

        public sealed class SyncOnly : IDisposable
        {
            public void Dispose()
            {
            }
        }

        public sealed class Both : IDisposable, IAsyncDisposable
        {
            public void Dispose()
            {
            }

            public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        }
        """;

    [TestCase("SyncOnly", "Implement IDisposable")]
    [TestCase("Both", "Implement IDisposable")]
    [TestCase("AsyncOnly", "Implement IAsyncDisposable")]
    public static void Message(string type, string message)
    {
        var code = """
            namespace N;

            public sealed class C
            {
                ↓private readonly SyncOnly f = new SyncOnly();
            }
            """.AssertReplace("SyncOnly", type);

        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic.WithMessage(message), Types, code);
    }

    [Test]
    public static void CancellationTokenRegistrationField()
    {
        var code = """
            namespace N;

            using System.Threading;

            public sealed class C
            {
                ↓private readonly CancellationTokenRegistration r;

                public C(CancellationToken token)
                {
                    this.r = token.Register(() => { });
                }
            }
            """;

        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
    }
}
