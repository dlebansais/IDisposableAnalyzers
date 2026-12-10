namespace IDisposableAnalyzers.Test.IDISP002DisposeMemberTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class CodeFix
{
    internal static partial class AsyncDisposable
    {
        [Test]
        public static void SyncOnlyFieldInAsyncDisposeAsync()
        {
            var before = """
                namespace N;

                using System;
                using System.Threading;
                using System.Threading.Tasks;

                public sealed class C : IAsyncDisposable
                {
                    ↓private readonly SemaphoreSlim gate = new SemaphoreSlim(1);

                    public async ValueTask DisposeAsync()
                    {
                        await Task.Delay(1).ConfigureAwait(false);
                    }
                }
                """;

            var after = """
                namespace N;

                using System;
                using System.Threading;
                using System.Threading.Tasks;

                public sealed class C : IAsyncDisposable
                {
                    private readonly SemaphoreSlim gate = new SemaphoreSlim(1);

                    public async ValueTask DisposeAsync()
                    {
                        await Task.Delay(1).ConfigureAwait(false);
                        this.gate.Dispose();
                    }
                }
                """;

            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
        }

        [Test]
        public static void SyncOnlyFieldInExpressionBodiedDisposeAsync()
        {
            var before = """
                namespace N;

                using System;
                using System.Threading;
                using System.Threading.Tasks;

                public sealed class C : IAsyncDisposable
                {
                    ↓private readonly SemaphoreSlim gate = new SemaphoreSlim(1);

                    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
                }
                """;

            var after = """
                namespace N;

                using System;
                using System.Threading;
                using System.Threading.Tasks;

                public sealed class C : IAsyncDisposable
                {
                    private readonly SemaphoreSlim gate = new SemaphoreSlim(1);

                    public ValueTask DisposeAsync()
                    {
                        this.gate.Dispose();
                        return ValueTask.CompletedTask;
                    }
                }
                """;

            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
        }

        [Test]
        public static void SyncOnlyFieldInDisposeAsyncReturningCompleted()
        {
            var before = """
                namespace N;

                using System;
                using System.Threading;
                using System.Threading.Tasks;

                public sealed class C : IAsyncDisposable
                {
                    ↓private readonly SemaphoreSlim gate = new SemaphoreSlim(1);

                    public ValueTask DisposeAsync()
                    {
                        return ValueTask.CompletedTask;
                    }
                }
                """;

            var after = """
                namespace N;

                using System;
                using System.Threading;
                using System.Threading.Tasks;

                public sealed class C : IAsyncDisposable
                {
                    private readonly SemaphoreSlim gate = new SemaphoreSlim(1);

                    public ValueTask DisposeAsync()
                    {
                        this.gate.Dispose();
                        return ValueTask.CompletedTask;
                    }
                }
                """;

            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
        }
    }
}
