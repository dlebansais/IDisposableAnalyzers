namespace IDisposableAnalyzers.Test.IDISP006ImplementIDisposableTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    internal static class OneTimeTearDown
    {
        private static readonly FieldAndPropertyDeclarationAnalyzer Analyzer = new();
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP006ImplementIDisposable);

        // By default, all the tests share the instance: a TearDown method disposes the value after the first one.
        [TestCase("private readonly Disposable disposable = new();", "[TearDown] public void Delete() => this.disposable.Dispose();")]
        [TestCase("private readonly Disposable disposable = new();", "[OneTimeTearDown] public void Delete() { }")]
        [TestCase("private readonly Disposable disposable = new();", "[Test] public void Delete() => this.disposable.Dispose();")]
        [TestCase("private readonly (Disposable, Disposable) disposable = (new Disposable(), new Disposable());", "[OneTimeTearDown] public void Delete() => this.disposable.Item1.Dispose();")]
        public static void InitializedAndNotDisposedInOneTimeTearDown(string member, string method)
        {
            var disposable = """
                namespace N
                {
                    using System;

                    public sealed class Disposable : IDisposable
                    {
                        public void Dispose()
                        {
                        }
                    }
                }
                """;

            var code = """
                namespace N
                {
                    using NUnit.Framework;

                    public sealed class Tests
                    {
                        ↓MEMBER

                        METHOD
                    }
                }
                """.AssertReplace("MEMBER", member).AssertReplace("METHOD", method);

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, disposable, code);
        }
    }
}
