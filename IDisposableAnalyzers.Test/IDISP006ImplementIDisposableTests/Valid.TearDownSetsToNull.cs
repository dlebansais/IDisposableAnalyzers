namespace IDisposableAnalyzers.Test.IDISP006ImplementIDisposableTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid
{
    // Setting the member to null in the cleanup method does not store another instance.
    [TestCase("SetUp", "TearDown", "this.disposable = new Disposable();", "this.disposable?.Dispose(); this.disposable = null;")]
    [TestCase("SetUp", "TearDown", "this.disposable = new Disposable();", "if (this.disposable != null) { this.disposable.Dispose(); this.disposable = null; }")]
    [TestCase("SetUp", "TearDown", "this.disposable = new Disposable();", "this.disposable!.Dispose(); this.disposable = null!;")]
    [TestCase("SetUp", "TearDown", "this.disposable = new Disposable();", "this.disposable?.Dispose(); this.disposable = default;")]
    [TestCase("OneTimeSetUp", "OneTimeTearDown", "this.disposable = new Disposable();", "this.disposable?.Dispose(); this.disposable = null;")]
    [TestCase("SetUp", "TearDown", "this.disposable = null; this.disposable = new Disposable();", "this.disposable?.Dispose();")]
    [TestCase("SetUp", "TearDown", "if (DateTime.Now.Hour > 1) { this.disposable = new Disposable(); } else { this.disposable = new Disposable(); }", "this.disposable?.Dispose();")]
    [TestCase("SetUp", "TearDown", "if (DateTime.Now.Hour > 1) { this.disposable = new Disposable(); return; } this.disposable = new Disposable();", "this.disposable?.Dispose(); this.disposable = null;")]
    [TestCase("SetUp", "TearDown", "this.Create(); } private void Create() { this.disposable = new Disposable();", "this.disposable?.Dispose();")]
    [TestCase("SetUp", "TearDown", "Create(); } private void Create() { this.disposable = new Disposable();", "this.disposable?.Dispose(); this.disposable = null;")]
    public static void SetToNullInTearDown(string initialize, string cleanup, string statements, string dispose)
    {
        var code = """
            namespace N
            {
                using System;
                using NUnit.Framework;

                public class Tests
                {
                    private Disposable? disposable;

                    [SetUp]
                    public void SetUp() { STATEMENTS }

                    [TearDown]
                    public void TearDown() { DISPOSE }

                    [Test]
                    public void Test() => Console.WriteLine(this.disposable);
                }
            }
            """.AssertReplace("[SetUp]", $"[{initialize}]")
               .AssertReplace("[TearDown]", $"[{cleanup}]")
               .AssertReplace("STATEMENTS", statements)
               .AssertReplace("DISPOSE", dispose);

        RoslynAssert.Valid(Analyzer, Disposable, code);
    }

    [Test]
    public static void SetToNullInTestCleanup()
    {
        var code = """
            namespace N
            {
                using Microsoft.VisualStudio.TestTools.UnitTesting;

                [TestClass]
                public class Tests
                {
                    private Disposable disposable = null!;

                    [TestInitialize]
                    public void Initialize() => this.disposable = new Disposable();

                    [TestCleanup]
                    public void Cleanup()
                    {
                        this.disposable.Dispose();
                        this.disposable = null!;
                    }
                }
            }
            """;

        RoslynAssert.Valid(Analyzer, Disposable, code);
    }

    [Test]
    public static void SetToNullInTearDownOfAnotherPart()
    {
        var part1 = """
            namespace N
            {
                using NUnit.Framework;

                public partial class Tests
                {
                    private Disposable? disposable;

                    [SetUp]
                    public void SetUp() => this.disposable = new Disposable();
                }
            }
            """;

        var part2 = """
            namespace N
            {
                using NUnit.Framework;

                public partial class Tests
                {
                    [TearDown]
                    public void TearDown()
                    {
                        this.disposable?.Dispose();
                        this.disposable = null;
                    }
                }
            }
            """;

        RoslynAssert.Valid(Analyzer, Disposable, part1, part2);
    }

    // Another type could assign the member, like one that a setup method assigns and that is not set to null.
    [TestCase("protected Disposable? disposable;")]
    [TestCase("public Disposable? disposable { get; set; }")]
    public static void AccessibleMemberSetToNullInTearDown(string member)
    {
        var code = """
            namespace N
            {
                using NUnit.Framework;

                public class Tests
                {
                    MEMBER

                    [SetUp]
                    public void SetUp() => this.disposable = new Disposable();

                    [TearDown]
                    public void TearDown()
                    {
                        this.disposable?.Dispose();
                        this.disposable = null;
                    }
                }
            }
            """.AssertReplace("MEMBER", member);

        RoslynAssert.Valid(Analyzer, Disposable, code);
    }
}
