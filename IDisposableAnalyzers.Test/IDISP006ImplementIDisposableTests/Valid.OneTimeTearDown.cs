namespace IDisposableAnalyzers.Test.IDISP006ImplementIDisposableTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid
{
    // NUnit calls a OneTimeTearDown method once, after the last test of the instance: the fixture does not need to implement IDisposable.
    [TestCase("private readonly Disposable disposable = new();", "public void Delete() => this.disposable.Dispose();")]
    [TestCase("private readonly Disposable disposable = new();", "public void Delete() { this.disposable.Dispose(); }")]
    [TestCase("private readonly Disposable disposable = new();", "public void Delete() => this.DeleteCore(); private void DeleteCore() => this.disposable.Dispose();")]
    [TestCase("private readonly Disposable disposable; public Tests() { this.disposable = new Disposable(); }", "public void Delete() => this.disposable.Dispose();")]
    [TestCase("private Disposable disposable { get; } = new();", "public void Delete() => this.disposable.Dispose();")]
    [TestCase("private readonly (Disposable, int) disposable = (new Disposable(), 1);", "public void Delete() => this.disposable.Item1.Dispose();")]
    public static void InitializedAndDisposedInOneTimeTearDown(string member, string method)
    {
        var code = """
            namespace N
            {
                using NUnit.Framework;

                [TestFixture]
                public sealed class Tests
                {
                    MEMBER

                    [OneTimeSetUp]
                    public void SetUp() => this.disposable.ToString();

                    [OneTimeTearDown]
                    METHOD

                    [Test]
                    public void Test() => Assert.That(this.disposable, Is.Not.Null);
                }
            }
            """.AssertReplace("MEMBER", member).AssertReplace("METHOD", method);

        RoslynAssert.Valid(Analyzer, Disposable, code);
    }

    [Test]
    public static void InitializedAndDisposedInOverrideOfOneTimeTearDown()
    {
        var code = """
            namespace N
            {
                using NUnit.Framework;

                public abstract class FixtureBase
                {
                    [OneTimeTearDown]
                    public abstract void Delete();
                }

                public sealed class Tests : FixtureBase
                {
                    private readonly Disposable disposable = new();

                    public override void Delete() => this.disposable.Dispose();
                }
            }
            """;

        RoslynAssert.Valid(Analyzer, Disposable, code);
    }

    [Test]
    public static void InitializedAndDisposedInOneTimeTearDownOfAnotherPart()
    {
        var part1 = """
            namespace N
            {
                public sealed partial class Tests
                {
                    private readonly Disposable disposable = new();
                }
            }
            """;

        var part2 = """
            namespace N
            {
                using NUnit.Framework;

                public sealed partial class Tests
                {
                    [OneTimeTearDown]
                    public void Delete() => this.disposable.Dispose();
                }
            }
            """;

        RoslynAssert.Valid(Analyzer, Disposable, part1, part2);
    }

    // MSTest creates an instance for each test.
    [Test]
    public static void InitializedAndDisposedInTestCleanup()
    {
        var code = """
            namespace N
            {
                using Microsoft.VisualStudio.TestTools.UnitTesting;

                [TestClass]
                public sealed class Tests
                {
                    private readonly Disposable disposable = new();

                    [TestCleanup]
                    public void Delete() => this.disposable.Dispose();
                }
            }
            """;

        RoslynAssert.Valid(Analyzer, Disposable, code);
    }
}
