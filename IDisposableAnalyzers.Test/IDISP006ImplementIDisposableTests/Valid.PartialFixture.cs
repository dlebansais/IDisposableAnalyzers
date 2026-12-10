namespace IDisposableAnalyzers.Test.IDISP006ImplementIDisposableTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid
{
    internal static class PartialFixture
    {
        [Test]
        public static void FieldDeclaredInOtherPartThanSetUpAndTearDown()
        {
            var part1 = @"
namespace N
{
    using System.IO;

    public partial class Tests
    {
        private MemoryStream? stream;
    }
}";
            var part2 = @"
namespace N
{
    using System.IO;
    using NUnit.Framework;

    [TestFixture]
    public partial class Tests
    {
        [SetUp]
        public void SetUp()
        {
            this.stream = new MemoryStream();
        }

        [TearDown]
        public void TearDown()
        {
            this.stream?.Dispose();
        }

        [Test]
        public void Test()
        {
        }
    }
}";
            RoslynAssert.Valid(Analyzer, part1, part2);
        }

        [Test]
        public static void SetUpAndTearDownInDifferentParts()
        {
            var part1 = @"
namespace N
{
    using System.IO;
    using NUnit.Framework;

    public partial class Tests
    {
        private MemoryStream? stream;

        [OneTimeTearDown]
        public void OneTimeTearDown()
        {
            this.stream?.Dispose();
        }
    }
}";
            var part2 = @"
namespace N
{
    using System.IO;
    using NUnit.Framework;

    [TestFixture]
    public partial class Tests
    {
        [OneTimeSetUp]
        public void OneTimeSetUp()
        {
            this.stream = new MemoryStream();
        }

        [Test]
        public void Test()
        {
        }
    }
}";
            RoslynAssert.Valid(Analyzer, part1, part2);
        }
    }
}
