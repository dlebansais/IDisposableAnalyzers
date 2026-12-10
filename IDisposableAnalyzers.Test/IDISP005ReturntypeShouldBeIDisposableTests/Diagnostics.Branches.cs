namespace IDisposableAnalyzers.Test.IDISP005ReturnTypeShouldBeIDisposableTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    internal static class Branches
    {
        private static readonly ReturnValueAnalyzer Analyzer = new();
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP005ReturnTypeShouldBeIDisposable);

        [TestCase("=> ↓i == 0 ? File.OpenRead(string.Empty) : File.OpenWrite(string.Empty);")]
        [TestCase("{ return ↓i == 0 ? File.OpenRead(string.Empty) : File.OpenWrite(string.Empty); }")]
        [TestCase("{ return ↓(i == 0 ? File.OpenRead(string.Empty) : File.OpenWrite(string.Empty)); }")]
        [TestCase("=> ↓i switch { 0 => File.OpenRead(string.Empty), _ => File.OpenWrite(string.Empty) };")]
        [TestCase("{ return ↓i switch { 0 => File.OpenRead(string.Empty), _ => File.OpenWrite(string.Empty) }; }")]
        [TestCase("{ return ↓i switch { 0 => File.OpenRead(string.Empty), _ => null }; }")]
        [TestCase("{ return ↓i == 0 ? File.OpenRead(string.Empty) : null; }")]
        public static void CreatedInBranchReturnedAsObject(string body)
        {
            var code = @"
namespace N
{
    using System.IO;

    public sealed class C
    {
        public object? M(int i) BODY
    }
}".AssertReplace("BODY", body);
            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }

        [TestCase("return ↓flag ? (flag ? File.OpenRead(string.Empty) : null) : null;")]
        [TestCase("return ↓flag ? (flag ? File.OpenRead(string.Empty) : null) : string.Empty;")]
        [TestCase("return ↓flag ? null : (flag ? File.OpenRead(string.Empty) : null);")]
        [TestCase("return ↓flag ? (flag switch { true => File.OpenRead(string.Empty), _ => null }) : null;")]
        [TestCase("return ↓flag switch { true => (flag ? File.OpenRead(string.Empty) : null), _ => null };")]
        public static void CreatedInParenthesizedNestedBranch(string statement)
        {
            var code = @"
namespace N
{
    using System.IO;

    public sealed class C
    {
        public static object? M(bool flag)
        {
            STATEMENT
        }
    }
}".AssertReplace("STATEMENT", statement);
            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }
    }
}
