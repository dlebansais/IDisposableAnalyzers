namespace IDisposableAnalyzers.Test.IDISP006ImplementIDisposableTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    internal static class TupleElementAssigned
    {
        [TestCase("this.pair.Item1 = File.OpenRead(file);")]
        [TestCase("pair.Item1 = File.OpenRead(file);")]
        public static void FieldElementAssignedInMethod(string statement)
        {
            var code = @"
namespace N
{
    using System.IO;

    public sealed class C
    {
        ↓private (FileStream?, int) pair;

        public void M(string file)
        {
            this.pair.Item1 = File.OpenRead(file);
        }
    }
}".AssertReplace("this.pair.Item1 = File.OpenRead(file);", statement);

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic.WithMessage("Implement IDisposable"), code);
        }
    }
}
