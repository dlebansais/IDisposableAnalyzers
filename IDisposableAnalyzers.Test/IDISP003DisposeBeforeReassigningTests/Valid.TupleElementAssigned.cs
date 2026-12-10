namespace IDisposableAnalyzers.Test.IDISP003DisposeBeforeReassigningTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

// ReSharper disable once UnusedTypeParameter
internal static partial class Valid<T>
{
    [TestCase("this.pair.Item1?.Dispose();")]
    [TestCase("pair.Item1?.Dispose();")]
    [TestCase("(this.pair.Item1 as System.IDisposable)?.Dispose();")]
    public static void TupleMemberElementAssignedInMethodDisposedBefore(string dispose)
    {
        var code = """
            namespace N
            {
                using System;
                using System.IO;

                public sealed class C : IDisposable
                {
                    private (Stream?, int) pair;

                    public void M(string file)
                    {
                        // dispose
                        this.pair.Item1 = File.OpenRead(file);
                    }

                    public void Dispose()
                    {
                        this.pair.Item1?.Dispose();
                    }
                }
            }
            """.AssertReplace("// dispose", dispose);
        RoslynAssert.Valid(Analyzer, Descriptor, code);
    }

    [Test]
    public static void TupleMemberElementAssignedInjectedInMethod()
    {
        var code = """
            namespace N
            {
                using System.IO;

                public class C
                {
                    private (Stream?, int) pair;

                    public void M(Stream stream)
                    {
                        this.pair.Item1 = stream;
                    }
                }
            }
            """;
        RoslynAssert.Valid(Analyzer, Descriptor, code);
    }

    [Test]
    public static void TupleMemberElementAssignedInjectedAndCreated()
    {
        var code = """
            namespace N
            {
                using System.IO;

                public class C
                {
                    private (Stream?, int) pair;

                    public void Set(Stream stream)
                    {
                        this.pair.Item1 = stream;
                    }

                    public void M(string file)
                    {
                        this.pair.Item1 = File.OpenRead(file);
                    }
                }
            }
            """;
        RoslynAssert.Valid(Analyzer, Descriptor, code);
    }

    [TestCase("this.pair.Item1 = this.pair.Item1 ?? File.OpenRead(file);")]
    [TestCase("this.pair.Item1 ??= File.OpenRead(file);")]
    public static void TupleMemberElementLazy(string statement)
    {
        var code = """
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
            }
            """.AssertReplace("this.pair.Item1 = this.pair.Item1 ?? File.OpenRead(file);", statement);
        RoslynAssert.Valid(Analyzer, Descriptor, code);
    }

    [Test]
    public static void TupleMemberElementAssignedInSetUpDisposedInTearDown()
    {
        var code = """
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
            }
            """;
        RoslynAssert.Valid(Analyzer, Descriptor, code);
    }
}
