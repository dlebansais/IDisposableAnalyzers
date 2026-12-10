namespace IDisposableAnalyzers.Test.IDISP011DontReturnDisposedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    internal static class Branches
    {
        private static readonly ReturnValueAnalyzer Analyzer = new();
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP011DontReturnDisposed);

        [TestCase("return flag ? ↓stream : null;")]
        [TestCase("return flag ? null : ↓stream;")]
        [TestCase("return (flag ? ↓stream : null);")]
        [TestCase("return flag switch { true => ↓stream, _ => null };")]
        [TestCase("return flag ? (flag ? ↓stream : null) : null;")]
        [TestCase("return flag ? null : (flag switch { true => ↓stream, _ => null });")]
        public static void DisposedLocalReturnedInBranch(string statement)
        {
            var code = @"
namespace N
{
    using System.IO;

    public sealed class C
    {
        public Stream? M(bool flag)
        {
            var stream = File.OpenRead(string.Empty);
            stream.Dispose();
            STATEMENT
        }
    }
}".AssertReplace("STATEMENT", statement);
            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }

        [TestCase("return flag ? ↓stream : null;")]
        [TestCase("return flag switch { true => ↓stream, _ => null };")]
        public static void LocalFromUsingReturnedInBranch(string statement)
        {
            var code = @"
namespace N
{
    using System.IO;

    public sealed class C
    {
        public object? M(bool flag)
        {
            using var stream = File.OpenRead(string.Empty);
            STATEMENT
        }
    }
}".AssertReplace("STATEMENT", statement);
            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }
    }
}
