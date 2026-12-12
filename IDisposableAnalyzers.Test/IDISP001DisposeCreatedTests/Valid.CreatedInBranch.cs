namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid<T>
{
    // https://github.com/DotNetAnalyzers/IDisposableAnalyzers/issues/515
    [TestCase("if (local is null) { local = new Disposable(); System.Threading.Interlocked.CompareExchange(ref this.disposable, local, null); }")]
    [TestCase("if (local is null) { local = new Disposable(); var old = System.Threading.Interlocked.CompareExchange(ref this.disposable, local, null); if (old is { }) { local.Dispose(); local = old; } }")]
    [TestCase("if (local is null) { local = new Disposable(); this.disposable?.Dispose(); this.disposable = local; }")]
    [TestCase("if (local is null) { Create(out local); this.disposable?.Dispose(); this.disposable = local; }")]
    [TestCase("if (local is null) { local = new Disposable(); local.Dispose(); }")]
    [TestCase("if (local is { }) { local.ToString(); } else { local = new Disposable(); this.disposable?.Dispose(); this.disposable = local; }")]
    [TestCase("if (local is { }) { local.ToString(); } else if (local is null) { local = new Disposable(); this.disposable?.Dispose(); this.disposable = local; }")]
    public static void CreatedAndHandledInTheSameBranch(string statement)
    {
        var code = """
            namespace N
            {
                using System;

                public sealed class C : IDisposable
                {
                    private Disposable? disposable;

                    public C() => this.disposable = null;

                    public string? M()
                    {
                        var local = this.disposable;
                        STATEMENT
                        return local?.ToString();
                    }

                    public void Dispose() => this.disposable?.Dispose();

                    private static void Create(out Disposable created) => created = new Disposable();
                }
            }
            """.AssertReplace("STATEMENT", statement);
        RoslynAssert.Valid(Analyzer, Disposable, code);
    }
}
