namespace IDisposableAnalyzers.Test.IDISP003DisposeBeforeReassigningTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    private const string TearDownSetsToNullCode = """
        namespace N
        {
            using System;
            using NUnit.Framework;

            public sealed class Disposable : IDisposable
            {
                public void Dispose()
                {
                }
            }

            public class Tests
            {
                private Disposable? disposable;

                [SetUp]
                public void SetUp() { STATEMENTS }

                [TearDown]
                public void TearDown() { DISPOSE }

                [Test]
                public void Test() { TEST }
            }
        }
        """;

    // The previous value is not always disposed by the cleanup method before the assignment.
    [TestCase("↓this.disposable = new Disposable();", "↓this.disposable = null;", "")]
    [TestCase("this.disposable = new Disposable(); ↓this.disposable = new Disposable();", "this.disposable?.Dispose(); this.disposable = null;", "")]
    [TestCase("this.disposable = new Disposable(); if (DateTime.Now.Hour > 1) { ↓this.disposable = new Disposable(); }", "this.disposable?.Dispose();", "")]
    [TestCase("this.disposable = new Disposable();", "this.disposable?.Dispose(); this.disposable = null;", "↓this.disposable = null;")]
    [TestCase("for (var i = 0; i < 2; i++) { ↓this.disposable = new Disposable(); }", "this.disposable?.Dispose(); this.disposable = null;", "")]
    [TestCase("↓this.disposable = new Disposable();", "this.disposable?.Dispose(); this.disposable = null;", "↓this.disposable = new Disposable();")]
    [TestCase("this.Create(); } private void Create() { ↓this.disposable = new Disposable();", "this.disposable?.Dispose();", "this.Create();")]
    [TestCase("this.Create(); this.Create(); } private void Create() { ↓this.disposable = new Disposable();", "this.disposable?.Dispose();", "")]
    public static void NotDisposedBefore(string statements, string dispose, string test)
    {
        var code = TearDownSetsToNullCode.AssertReplace("STATEMENTS", statements)
                                         .AssertReplace("DISPOSE", dispose)
                                         .AssertReplace("TEST", test);

        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
    }
}
