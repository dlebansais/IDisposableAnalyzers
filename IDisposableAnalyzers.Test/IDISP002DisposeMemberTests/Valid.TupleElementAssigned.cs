namespace IDisposableAnalyzers.Test.IDISP002DisposeMemberTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid
{
    internal static class TupleElementAssigned
    {
        [TestCase("(FileStream, int)", "this.pair.Item1 = File.OpenRead(file);", "this.pair.Item1.Dispose();")]
        [TestCase("(FileStream?, int)", "this.pair.Item1 = File.OpenRead(file);", "this.pair.Item1?.Dispose();")]
        [TestCase("(int, FileStream)", "pair.Item2 = File.OpenRead(file);", "pair.Item2.Dispose();")]
        [TestCase("(FileStream Reader, int Count)", "this.pair.Reader = File.OpenRead(file);", "this.pair.Item1.Dispose();")]
        public static void FieldElementDisposed(string type, string statement, string dispose)
        {
            var code = @"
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
            // dispose
        }
    }
}".AssertReplace("(FileStream, int)", type)
  .AssertReplace("this.pair.Item1 = File.OpenRead(file);", statement)
  .AssertReplace("// dispose", dispose);

            RoslynAssert.Valid(Analyzer, code);
        }

        [Test]
        public static void FieldElementAssignedInjected()
        {
            var code = @"
namespace N
{
    using System;
    using System.IO;

    public sealed class C : IDisposable
    {
        private (Stream?, int) pair;

        public void M(Stream stream)
        {
            this.pair.Item1 = stream;
        }

        public void Dispose()
        {
        }
    }
}";

            RoslynAssert.Valid(Analyzer, code);
        }

        [Test]
        public static void FieldElementDisposedBeforeReassigning()
        {
            var code = @"
namespace N
{
    using System;
    using System.IO;

    public sealed class C : IDisposable
    {
        private (Stream?, int) pair;

        public void M(string file)
        {
            this.pair.Item1?.Dispose();
            this.pair.Item1 = File.OpenRead(file);
        }

        public void Dispose()
        {
            this.pair.Item1?.Dispose();
        }
    }
}";

            RoslynAssert.Valid(Analyzer, code);
        }

        [Test]
        public static void FieldElementAssignedInSetUpDisposedInTearDown()
        {
            var code = @"
namespace N
{
    using System.IO;
    using NUnit.Framework;

    public class Tests
    {
        private (Stream?, int) pair;

        [SetUp]
        public void SetUp()
        {
            this.pair.Item1 = File.OpenRead(string.Empty);
        }

        [TearDown]
        public void TearDown()
        {
            this.pair.Item1?.Dispose();
        }
    }
}";

            RoslynAssert.Valid(Analyzer, code);
        }

        [TestCase("this.pair.Item1 = this.pair.Item1 ?? File.OpenRead(file);")]
        [TestCase("this.pair.Item1 ??= File.OpenRead(file);")]
        public static void FieldElementLazy(string statement)
        {
            var code = @"
namespace N
{
    using System;
    using System.IO;

    public sealed class C : IDisposable
    {
        private (Stream?, int) pair;

        public Stream M(string file)
        {
            this.pair.Item1 = this.pair.Item1 ?? File.OpenRead(file);
            return this.pair.Item1;
        }

        public void Dispose()
        {
            this.pair.Item1?.Dispose();
        }
    }
}".AssertReplace("this.pair.Item1 = this.pair.Item1 ?? File.OpenRead(file);", statement);

            RoslynAssert.Valid(Analyzer, code);
        }
    }
}
