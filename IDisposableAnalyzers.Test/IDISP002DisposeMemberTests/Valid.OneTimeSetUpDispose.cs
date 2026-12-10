namespace IDisposableAnalyzers.Test.IDISP002DisposeMemberTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid
{
    internal static class OneTimeSetUpDispose
    {
        [TestCase("")]
        [TestCase("[OneTimeTearDown] public void OneTimeTearDown() { }")]
        public static void FieldAssignedInOneTimeSetUpDisposedInFixtureDispose(string tearDown)
        {
            var code = @"
namespace N
{
    using System;
    using NUnit.Framework;

    [TestFixture]
    public sealed class Tests : IDisposable
    {
        private Disposable? disposable;

        [OneTimeSetUp]
        public void OneTimeSetUp()
        {
            this.disposable = new Disposable();
        }

        TEARDOWN

        [Test]
        public void Test()
        {
        }

        public void Dispose()
        {
            this.disposable?.Dispose();
        }
    }
}".AssertReplace("TEARDOWN", tearDown);
            RoslynAssert.Valid(Analyzer, DisposableCode, code);
        }
    }
}
