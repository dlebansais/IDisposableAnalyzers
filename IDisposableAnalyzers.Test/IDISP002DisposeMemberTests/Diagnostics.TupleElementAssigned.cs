namespace IDisposableAnalyzers.Test.IDISP002DisposeMemberTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    internal static class TupleElementAssigned
    {
        private static readonly FieldAndPropertyDeclarationAnalyzer Analyzer = new();
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP002DisposeMember);

        [TestCase("(FileStream, int)", "this.pair.Item1 = File.OpenRead(file);", "")]
        [TestCase("(FileStream, int)", "pair.Item1 = File.OpenRead(file);", "")]
        [TestCase("(int, FileStream)", "this.pair.Item2 = File.OpenRead(file);", "")]
        [TestCase("(FileStream Reader, int Count)", "this.pair.Reader = File.OpenRead(file);", "")]
        [TestCase("(FileStream, FileStream)", "this.pair.Item2 = File.OpenRead(file);", "this.pair.Item1.Dispose();")]
        public static void FieldElementAssignedInMethod(string type, string statement, string dispose)
        {
            var code = @"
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
            // dispose
        }
    }
}".AssertReplace("(FileStream, int)", type)
  .AssertReplace("this.pair.Item1 = File.OpenRead(file);", statement)
  .AssertReplace("// dispose", dispose);

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }

        [Test]
        public static void FieldElementAssignedInOtherPart()
        {
            var part1 = @"
namespace N
{
    using System;
    using System.IO;

    public sealed partial class C : IDisposable
    {
        ↓private (FileStream, int) pair;

        public void Dispose()
        {
        }
    }
}";

            var part2 = @"
namespace N
{
    using System.IO;

    public sealed partial class C
    {
        public void M(string file)
        {
            this.pair.Item1 = File.OpenRead(file);
        }
    }
}";

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, part1, part2);
        }

        [Test]
        public static void FieldElementAssignedInSetUpNotDisposedInTearDown()
        {
            var code = @"
namespace N
{
    using System.IO;
    using NUnit.Framework;

    public class Tests
    {
        ↓private (Stream?, Stream?) pair;

        [SetUp]
        public void SetUp()
        {
            this.pair.Item1 = File.OpenRead(string.Empty);
            this.pair.Item2 = File.OpenRead(string.Empty);
        }

        [TearDown]
        public void TearDown()
        {
            this.pair.Item1?.Dispose();
        }
    }
}";

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }
    }
}
