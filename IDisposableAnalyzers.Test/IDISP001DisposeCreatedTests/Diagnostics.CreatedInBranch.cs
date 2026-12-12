namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    internal static class CreatedInBranch
    {
        private static readonly AssignmentAnalyzer Analyzer = new();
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

        // The value is created before the branch, in the other branch, or in the same branch after the previous value is handled.
        [TestCase("↓local = new Disposable(); if (flag) { this.disposable = local; }")]
        [TestCase("if (flag) { ↓local = new Disposable(); } else { this.disposable = local; }")]
        [TestCase("if (flag) { this.disposable = local; ↓local = new Disposable(); }")]
        [TestCase("if (flag) { ↓local = new Disposable(); if (local.ToString() == string.Empty) { this.disposable = local; } }")]
        public static void HandledInAnotherBranch(string statement)
        {
            var code = """
                namespace N
                {
                    using System;

                    public sealed class C : IDisposable
                    {
                        private Disposable? disposable;

                        public string? M(bool flag)
                        {
                            var local = this.disposable;
                            STATEMENT
                            return local?.ToString();
                        }

                        public void Dispose() => this.disposable?.Dispose();
                    }
                }
                """.AssertReplace("STATEMENT", statement);
            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, Disposable, code);
        }
    }
}
