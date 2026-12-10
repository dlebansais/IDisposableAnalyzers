namespace IDisposableAnalyzers.Test.IDISP006ImplementIDisposableTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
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

    // A member declared as object is async-only when every created value assigned to it is.
    [TestCase("new AsyncOnly()", "Implement IAsyncDisposable")]
    [TestCase("Create()", "Implement IAsyncDisposable")]
    [TestCase("new SyncOnly()", "Implement IDisposable")]
    [TestCase("new Both()", "Implement IDisposable")]
    [TestCase("flag ? new AsyncOnly() : new SyncOnly()", "Implement IDisposable")]
    public static void MessageForObjectMember(string value, string message)
    {
        var code = """
            namespace N;

            public sealed class C
            {
                ↓private readonly object f;

                public C(bool flag)
                {
                    this.f = new AsyncOnly();
                }

                private static object Create() => new AsyncOnly();
            }
            """.AssertReplace("this.f = new AsyncOnly();", $"this.f = {value};");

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
