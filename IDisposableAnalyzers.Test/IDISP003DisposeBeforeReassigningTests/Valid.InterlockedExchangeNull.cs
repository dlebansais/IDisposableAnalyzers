namespace IDisposableAnalyzers.Test.IDISP003DisposeBeforeReassigningTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid<T>
{
    [TestCase("Interlocked.Exchange(ref this.stream, null)?.Dispose();")]
    [TestCase("Interlocked.Exchange(ref this.stream, default)?.Dispose();")]
    [TestCase("Interlocked.CompareExchange(ref this.stream, null, this.stream)?.Dispose();")]
    public static void SetUpAssignsTearDownExchangesNull(string statement)
    {
        var code = """
            namespace N
            {
                using System.IO;
                using System.Threading;
                using NUnit.Framework;

                [TestFixture]
                public class Tests
                {
                    private Stream? stream;

                    [SetUp]
                    public void SetUp()
                    {
                        this.stream = File.OpenRead(string.Empty);
                    }

                    [TearDown]
                    public void TearDown()
                    {
                        Interlocked.Exchange(ref this.stream, null)?.Dispose();
                    }
                }
            }
            """.AssertReplace("Interlocked.Exchange(ref this.stream, null)?.Dispose();", statement);
        RoslynAssert.Valid(Analyzer, code);
    }

    [TestCase("var s = Interlocked.CompareExchange(ref this.stream, null, null);")]
    [TestCase("_ = Interlocked.CompareExchange(ref this.stream, null, null);")]
    public static void SetUpAssignsTestReadsWithCompareExchange(string statement)
    {
        var code = """
            namespace N
            {
                using System.IO;
                using System.Threading;
                using NUnit.Framework;

                [TestFixture]
                public class Tests
                {
                    private Stream? stream;

                    [SetUp]
                    public void SetUp()
                    {
                        this.stream = File.OpenRead(string.Empty);
                    }

                    [TearDown]
                    public void TearDown()
                    {
                        this.stream?.Dispose();
                    }

                    [Test]
                    public void Test()
                    {
                        var s = Interlocked.CompareExchange(ref this.stream, null, null);
                    }
                }
            }
            """.AssertReplace("var s = Interlocked.CompareExchange(ref this.stream, null, null);", statement);
        RoslynAssert.Valid(Analyzer, code);
    }
}
