namespace IDisposableAnalyzers.Test.IDISP012PropertyShouldNotReturnCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    internal static class Branches
    {
        [TestCase("public Stream? P => ↓this.flag ? (this.flag ? new MemoryStream() : null) : null;")]
        [TestCase("public Stream? P => ↓this.flag ? null : (this.flag switch { true => new MemoryStream(), _ => null });")]
        public static void CreatedInParenthesizedNestedBranch(string property)
        {
            var code = @"
namespace N
{
    using System.IO;

    public sealed class C
    {
        private bool flag = true;

        PROPERTY
    }
}".AssertReplace("PROPERTY", property);
            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }
    }
}
