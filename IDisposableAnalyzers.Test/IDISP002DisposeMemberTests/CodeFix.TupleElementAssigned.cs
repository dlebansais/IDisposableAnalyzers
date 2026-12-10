namespace IDisposableAnalyzers.Test.IDISP002DisposeMemberTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class CodeFix
{
    internal static class TupleElementAssigned
    {
        private static readonly FieldAndPropertyDeclarationAnalyzer Analyzer = new();
        private static readonly DisposeMemberFix Fix = new();
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP002DisposeMember);

        [TestCase("(FileStream, int)", "this.pair.Item1 = File.OpenRead(file);", "this.pair.Item1.Dispose();")]
        [TestCase("(FileStream?, int)", "this.pair.Item1 = File.OpenRead(file);", "this.pair.Item1?.Dispose();")]
        [TestCase("(int, FileStream)", "this.pair.Item2 = File.OpenRead(file);", "this.pair.Item2.Dispose();")]
        [TestCase("(FileStream Reader, int Count)", "this.pair.Reader = File.OpenRead(file);", "this.pair.Reader.Dispose();")]
        public static void FieldElementAssignedInMethod(string type, string statement, string fixedStatement)
        {
            var before = @"
namespace N
{
    using System;
    using System.IO;

    public sealed class C : IDisposable
    {
        ↓private (FileStream, int) pair;

        public void M(string file)
        {
            this.pair.Item1 = File.OpenRead(file);
        }

        public void Dispose()
        {
        }
    }
}".AssertReplace("(FileStream, int)", type)
  .AssertReplace("this.pair.Item1 = File.OpenRead(file);", statement);

            var after = @"
namespace N
{
    using System;
    using System.IO;

    public sealed class C : IDisposable
    {
        private (FileStream, int) pair;

        public void M(string file)
        {
            this.pair.Item1 = File.OpenRead(file);
        }

        public void Dispose()
        {
            // statement
        }
    }
}".AssertReplace("(FileStream, int)", type)
  .AssertReplace("this.pair.Item1 = File.OpenRead(file);", statement)
  .AssertReplace("// statement", fixedStatement);

            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
        }
    }
}
