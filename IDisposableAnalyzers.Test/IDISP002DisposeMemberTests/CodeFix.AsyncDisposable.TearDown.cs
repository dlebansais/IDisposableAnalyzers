namespace IDisposableAnalyzers.Test.IDISP002DisposeMemberTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class CodeFix
{
    internal static partial class AsyncDisposable
    {
        private static readonly DisposeInTearDownFix TearDownFix = new();

        [Test]
        public static void FieldInTestFixtureWithVoidTearDown()
        {
            var before = """
                namespace N;

                using NUnit.Framework;

                public class Tests
                {
                    ↓private AsyncOnly? f;

                    [SetUp]
                    public void SetUp()
                    {
                        this.f = new AsyncOnly();
                    }

                    [TearDown]
                    public void TearDown()
                    {
                    }
                }
                """;

            var after = """
                namespace N;

                using System.Threading.Tasks;
                using NUnit.Framework;

                public class Tests
                {
                    private AsyncOnly? f;

                    [SetUp]
                    public void SetUp()
                    {
                        this.f = new AsyncOnly();
                    }

                    [TearDown]
                    public async Task TearDown()
                    {
                        if (this.f is not null)
                        {
                            await this.f.DisposeAsync().ConfigureAwait(false);
                        }
                    }
                }
                """;

            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, [AsyncOnlyCode, before], after);
            RoslynAssert.CodeFix(Analyzer, TearDownFix, ExpectedDiagnostic, [AsyncOnlyCode, before], after);
        }

        [Test]
        public static void FieldInTestFixtureWithAsyncTearDown()
        {
            var before = """
                namespace N;

                using System.Threading.Tasks;
                using NUnit.Framework;

                public class Tests
                {
                    ↓private AsyncOnly? f;

                    [SetUp]
                    public void SetUp()
                    {
                        this.f = new AsyncOnly();
                    }

                    [TearDown]
                    public async Task TearDown()
                    {
                        await Task.Yield();
                    }
                }
                """;

            var after = """
                namespace N;

                using System.Threading.Tasks;
                using NUnit.Framework;

                public class Tests
                {
                    private AsyncOnly? f;

                    [SetUp]
                    public void SetUp()
                    {
                        this.f = new AsyncOnly();
                    }

                    [TearDown]
                    public async Task TearDown()
                    {
                        await Task.Yield();
                        if (this.f is not null)
                        {
                            await this.f.DisposeAsync().ConfigureAwait(false);
                        }
                    }
                }
                """;

            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, [AsyncOnlyCode, before], after);
            RoslynAssert.CodeFix(Analyzer, TearDownFix, ExpectedDiagnostic, [AsyncOnlyCode, before], after);
        }

        [Test]
        public static void FieldInTestFixtureWithExpressionBodiedTearDown()
        {
            var before = """
                namespace N;

                using System;
                using NUnit.Framework;

                public class Tests
                {
                    ↓private AsyncOnly? f;

                    [SetUp]
                    public void SetUp()
                    {
                        this.f = new AsyncOnly();
                    }

                    [TearDown]
                    public void TearDown() => GC.Collect();
                }
                """;

            var after = """
                namespace N;

                using System;
                using System.Threading.Tasks;
                using NUnit.Framework;

                public class Tests
                {
                    private AsyncOnly? f;

                    [SetUp]
                    public void SetUp()
                    {
                        this.f = new AsyncOnly();
                    }

                    [TearDown]
                    public async Task TearDown()
                    {
                        GC.Collect();
                        if (this.f is not null)
                        {
                            await this.f.DisposeAsync().ConfigureAwait(false);
                        }
                    }
                }
                """;

            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, [AsyncOnlyCode, before], after);
            RoslynAssert.CodeFix(Analyzer, TearDownFix, ExpectedDiagnostic, [AsyncOnlyCode, before], after);
        }

        [Test]
        public static void NotNullFieldInTestFixture()
        {
            var before = """
                namespace N;

                using System.Threading.Tasks;
                using NUnit.Framework;

                public class Tests
                {
                    ↓private AsyncOnly f = null!;

                    [SetUp]
                    public void SetUp()
                    {
                        this.f = new AsyncOnly();
                    }

                    [TearDown]
                    public async Task TearDown()
                    {
                        await Task.Yield();
                    }
                }
                """;

            var after = """
                namespace N;

                using System.Threading.Tasks;
                using NUnit.Framework;

                public class Tests
                {
                    private AsyncOnly f = null!;

                    [SetUp]
                    public void SetUp()
                    {
                        this.f = new AsyncOnly();
                    }

                    [TearDown]
                    public async Task TearDown()
                    {
                        await Task.Yield();
                        await this.f.DisposeAsync().ConfigureAwait(false);
                    }
                }
                """;

            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, [AsyncOnlyCode, before], after);
            RoslynAssert.CodeFix(Analyzer, TearDownFix, ExpectedDiagnostic, [AsyncOnlyCode, before], after);
        }

        [Test]
        public static void FieldInTestFixtureWithoutTearDown()
        {
            var before = """
                namespace N;

                using NUnit.Framework;

                public class Tests
                {
                    ↓private AsyncOnly? f;

                    [SetUp]
                    public void SetUp()
                    {
                        this.f = new AsyncOnly();
                    }
                }
                """;

            var after = """
                namespace N;

                using System.Threading.Tasks;
                using NUnit.Framework;

                public class Tests
                {
                    private AsyncOnly? f;

                    [SetUp]
                    public void SetUp()
                    {
                        this.f = new AsyncOnly();
                    }

                    [TearDown]
                    public async Task TearDown()
                    {
                        if (this.f is not null)
                        {
                            await this.f.DisposeAsync().ConfigureAwait(false);
                        }
                    }
                }
                """;

            RoslynAssert.CodeFix(Analyzer, TearDownFix, ExpectedDiagnostic, [AsyncOnlyCode, before], after);
        }

        [Test]
        public static void FieldInTestFixtureWithoutOneTimeTearDown()
        {
            var before = """
                namespace N;

                using NUnit.Framework;

                public class Tests
                {
                    ↓private AsyncOnly? f;

                    [OneTimeSetUp]
                    public void OneTimeSetUp()
                    {
                        this.f = new AsyncOnly();
                    }
                }
                """;

            var after = """
                namespace N;

                using System.Threading.Tasks;
                using NUnit.Framework;

                public class Tests
                {
                    private AsyncOnly? f;

                    [OneTimeSetUp]
                    public void OneTimeSetUp()
                    {
                        this.f = new AsyncOnly();
                    }

                    [OneTimeTearDown]
                    public async Task OneTimeTearDown()
                    {
                        if (this.f is not null)
                        {
                            await this.f.DisposeAsync().ConfigureAwait(false);
                        }
                    }
                }
                """;

            RoslynAssert.CodeFix(Analyzer, TearDownFix, ExpectedDiagnostic, [AsyncOnlyCode, before], after);
        }

        [Test]
        public static void FieldInMSTestClassWithVoidTestCleanup()
        {
            var before = """
                namespace N;

                using System.Threading.Tasks;
                using Microsoft.VisualStudio.TestTools.UnitTesting;

                [TestClass]
                public class Tests
                {
                    ↓private AsyncOnly? f;

                    [TestInitialize]
                    public void Initialize()
                    {
                        this.f = new AsyncOnly();
                    }

                    [TestCleanup]
                    public void Cleanup()
                    {
                    }
                }
                """;

            var after = """
                namespace N;

                using System.Threading.Tasks;
                using Microsoft.VisualStudio.TestTools.UnitTesting;

                [TestClass]
                public class Tests
                {
                    private AsyncOnly? f;

                    [TestInitialize]
                    public void Initialize()
                    {
                        this.f = new AsyncOnly();
                    }

                    [TestCleanup]
                    public async Task Cleanup()
                    {
                        if (this.f is not null)
                        {
                            await this.f.DisposeAsync().ConfigureAwait(false);
                        }
                    }
                }
                """;

            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, [AsyncOnlyCode, before], after);
            RoslynAssert.CodeFix(Analyzer, TearDownFix, ExpectedDiagnostic, [AsyncOnlyCode, before], after);
        }

        [TestCase("public virtual void TearDown()", "_ = this.GetHashCode();")]
        [TestCase("public System.Threading.Tasks.Task TearDown()", "return System.Threading.Tasks.Task.CompletedTask;")]
        public static void NoFixForFieldInTestFixtureWhenTearDownCannotBecomeAsync(string signature, string statement)
        {
            var code = """
                namespace N;

                using NUnit.Framework;

                public class Tests
                {
                    ↓private AsyncOnly? f;

                    [SetUp]
                    public void SetUp()
                    {
                        this.f = new AsyncOnly();
                    }

                    [TearDown]
                    public virtual void TearDown()
                    {
                        _ = this.GetHashCode();
                    }
                }
                """.AssertReplace("public virtual void TearDown()", signature)
                   .AssertReplace("_ = this.GetHashCode();", statement);

            RoslynAssert.NoFix(Analyzer, Fix, ExpectedDiagnostic, [AsyncOnlyCode, code]);
            RoslynAssert.NoFix(Analyzer, TearDownFix, ExpectedDiagnostic, [AsyncOnlyCode, code]);
        }

        [Test]
        public static void NoFixForFieldInTestFixtureWhenTearDownIsCalled()
        {
            var code = """
                namespace N;

                using NUnit.Framework;

                public class Tests
                {
                    ↓private AsyncOnly? f;

                    [SetUp]
                    public void SetUp()
                    {
                        this.f = new AsyncOnly();
                    }

                    [TearDown]
                    public void TearDown()
                    {
                    }

                    [Test]
                    public void Test()
                    {
                        this.TearDown();
                    }
                }
                """;

            RoslynAssert.NoFix(Analyzer, Fix, ExpectedDiagnostic, [AsyncOnlyCode, code]);
            RoslynAssert.NoFix(Analyzer, TearDownFix, ExpectedDiagnostic, [AsyncOnlyCode, code]);
        }
    }
}
