namespace IDisposableAnalyzers.Test.IDISP003DisposeBeforeReassigningTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid<T>
{
    [TestCase("this.stream is null")]
    [TestCase("this.stream == null")]
    public static void InterlockedExchangeNullChecked(string condition)
    {
        var code = """
            namespace N
            {
                using System;
                using System.IO;
                using System.Threading;

                public sealed class C : IDisposable
                {
                    private Stream? stream = new MemoryStream();

                    public void EnsureOpen()
                    {
                        if (this.stream is null)
                        {
                            Interlocked.Exchange(ref this.stream, new MemoryStream());
                        }
                    }

                    public void Dispose()
                    {
                        this.stream?.Dispose();
                    }
                }
            }
            """.AssertReplace("this.stream is null", condition);
        RoslynAssert.Valid(Analyzer, code);
    }

    [TestCase("Interlocked.Exchange(ref this.stream, new MemoryStream());")]
    [TestCase("_ = Interlocked.Exchange(ref this.stream, new MemoryStream());")]
    public static void InterlockedExchangeOldDisposedAfter(string statement)
    {
        var code = """
            namespace N
            {
                using System;
                using System.IO;
                using System.Threading;

                public sealed class C : IDisposable
                {
                    private Stream? stream = new MemoryStream();

                    public void Reset()
                    {
                        var old = this.stream;
                        Interlocked.Exchange(ref this.stream, new MemoryStream());
                        old?.Dispose();
                    }

                    public void Dispose()
                    {
                        this.stream?.Dispose();
                    }
                }
            }
            """.AssertReplace("Interlocked.Exchange(ref this.stream, new MemoryStream());", statement);
        RoslynAssert.Valid(Analyzer, code);
    }

    [Test]
    public static void InterlockedExchangeInSetUpDisposedInTearDown()
    {
        var code = """
            namespace N
            {
                using System.IO;
                using System.Threading;
                using NUnit.Framework;

                [TestFixture]
                public sealed class Tests
                {
                    private Stream? stream;

                    [SetUp]
                    public void SetUp()
                    {
                        Interlocked.Exchange(ref this.stream, new MemoryStream());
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
            }
            """;
        RoslynAssert.Valid(Analyzer, code);
    }
}
