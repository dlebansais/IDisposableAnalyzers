namespace IDisposableAnalyzers.Test.IDISP002DisposeMemberTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid
{
    internal static class OneTimeSetUpDisposeAsync
    {
        [TestCase("", "await this.disposable.DisposeAsync().ConfigureAwait(false);")]
        [TestCase("[OneTimeTearDown] public void OneTimeTearDown() { }", "await this.disposable.DisposeAsync().ConfigureAwait(false);")]
        [TestCase("", "await this.disposable.DisposeAsync();")]
        [TestCase("", "this.disposable.Dispose();")]
        public static void FieldAssignedInOneTimeSetUpDisposedInFixtureDisposeAsync(string tearDown, string statement)
        {
            var code = @"
namespace N
{
    using System;
    using System.IO;
    using System.Threading.Tasks;
    using NUnit.Framework;

    [TestFixture]
    public sealed class Tests : IAsyncDisposable
    {
        private Stream disposable = Stream.Null;

        [OneTimeSetUp]
        public void OneTimeSetUp()
        {
            this.disposable = File.OpenRead(string.Empty);
        }

        TEARDOWN

        [Test]
        public void Test()
        {
        }

        public async ValueTask DisposeAsync()
        {
            STATEMENT
        }
    }
}".AssertReplace("TEARDOWN", tearDown).AssertReplace("STATEMENT", statement);
            RoslynAssert.Valid(Analyzer, code);
        }
    }
}
