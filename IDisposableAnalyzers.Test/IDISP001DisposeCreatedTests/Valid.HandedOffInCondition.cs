namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid<T>
{
    // The condition always runs, so it handles the value for both branches.
    [TestCase("if (Interlocked.CompareExchange(ref this.field, next, prior) == prior) { prior?.Dispose(); } else { next.Dispose(); }")]
    [TestCase("if (ReferenceEquals(Interlocked.CompareExchange(ref this.field, next, null), null)) { return; } next.Dispose();")]
    [TestCase("if (Interlocked.CompareExchange(ref this.field, next, null) is null) { return; } next.Dispose();")]
    [TestCase("if (Interlocked.CompareExchange(ref this.field, next, null) != null) { next.Dispose(); }")]
    [TestCase("if (flag && Interlocked.CompareExchange(ref this.field, next, null) is null) { return; } next.Dispose();")]
    [TestCase("if (flag && Interlocked.CompareExchange(ref this.field, next, null) is null) { prior?.Dispose(); } else { next.Dispose(); }")]
    [TestCase("if (!(flag && Interlocked.CompareExchange(ref this.field, next, null) is null)) { next.Dispose(); }")]
    [TestCase("if (this.map.TryAdd(1, next)) { return; } next.Dispose();")]
    [TestCase("if (this.set.Add(next)) { prior?.Dispose(); } else { next.Dispose(); }")]
    [TestCase("if (this.Store(next)) { prior?.Dispose(); }")]
    [TestCase("if (!this.Store(next) && flag) { prior?.Dispose(); }")]
    [TestCase("if (this.Store(next) == flag) { prior?.Dispose(); }")]
    [TestCase("if (flag) { if (this.Store(next)) { prior?.Dispose(); } } else { next.Dispose(); }")]
    public static void HandedOffInCondition(string statement)
    {
        var code = """
            namespace N
            {
                using System;
                using System.Collections.Concurrent;
                using System.Collections.Generic;
                using System.Threading;

                public sealed class C : IDisposable
                {
                    private readonly HashSet<Disposable> set = new();
                    private readonly ConcurrentDictionary<int, Disposable> map = new();
                    private Disposable? field;

                    public C() => Interlocked.Exchange(ref this.field, null);

                    public void M(bool flag, Disposable? prior)
                    {
                        var next = new Disposable();
                        STATEMENT
                    }

                    public void Dispose()
                    {
                        this.field?.Dispose();
                        foreach (var item in this.set)
                        {
                            item.Dispose();
                        }

                        foreach (var item in this.map.Values)
                        {
                            item.Dispose();
                        }
                    }

                    private bool Store(Disposable disposable)
                    {
                        this.set.Add(disposable);
                        return this.set.Count > 1;
                    }
                }
            }
            """.AssertReplace("STATEMENT", statement);
        RoslynAssert.Valid(Analyzer, Disposable, code);
    }
}
