namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    internal static class HandedOffInCondition
    {
        private static readonly LocalDeclarationAnalyzer Analyzer = new();
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP001DisposeCreated);

        private const string Disposable = """
            namespace N
            {
                using System;

                public class Disposable : IDisposable
                {
                    public void Dispose()
                    {
                    }
                }
            }
            """;

        // The method can refuse the value, or is not always called.
        [TestCase("if (Interlocked.CompareExchange(ref this.field, next, null) is null) { prior?.Dispose(); }")]
        [TestCase("if (flag || Interlocked.CompareExchange(ref this.field, next, null) is null) { prior?.Dispose(); } else { next.Dispose(); }")]
        [TestCase("if (!(flag && Interlocked.CompareExchange(ref this.field, next, null) is null)) { prior?.Dispose(); } else { next.Dispose(); }")]
        [TestCase("if (this.map.TryAdd(1, next)) { prior?.Dispose(); }")]
        [TestCase("if (this.set.Add(next)) { prior?.Dispose(); }")]
        [TestCase("if (flag && this.Store(next)) { prior?.Dispose(); }")]
        [TestCase("if (flag) { if (this.Store(next)) { prior?.Dispose(); } }")]
        [TestCase("if (prior is { } && (flag ? this.Store(next) : flag)) { prior.Dispose(); }")]
        public static void NotHandledOnEachPath(string statement)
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
                            ↓var next = new Disposable();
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
            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, Disposable, code);
        }
    }
}
