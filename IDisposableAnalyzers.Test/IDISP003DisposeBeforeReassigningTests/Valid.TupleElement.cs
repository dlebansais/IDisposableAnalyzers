namespace IDisposableAnalyzers.Test.IDISP003DisposeBeforeReassigningTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

// ReSharper disable once UnusedTypeParameter
internal static partial class Valid<T>
{
    [TestCase("pair.Item1.Dispose();")]
    [TestCase("pair.Item1?.Dispose();")]
    [TestCase("((System.IDisposable)pair.Item1).Dispose();")]
    public static void TupleLocalElementDisposedBeforeReassigning(string dispose)
    {
        var code = """
            namespace N
            {
                using System.IO;

                public static class C
                {
                    public static void M(string file)
                    {
                        var pair = (File.OpenRead(file), File.OpenRead(file));
                        pair.Item1.Dispose();
                        pair.Item1 = File.OpenRead(file);
                    }
                }
            }
            """.AssertReplace("pair.Item1.Dispose();", dispose);
        RoslynAssert.Valid(Analyzer, Descriptor, code);
    }

    [Test]
    public static void TupleLocalNamedElementDisposedBeforeReassigning()
    {
        var code = """
            namespace N
            {
                using System.IO;

                public static class C
                {
                    public static void M(string file)
                    {
                        var pair = (Reader: File.OpenRead(file), Writer: File.OpenRead(file));
                        pair.Reader.Dispose();
                        pair.Reader = File.OpenRead(file);
                        pair.Reader.Dispose();
                        pair.Writer.Dispose();
                    }
                }
            }
            """;
        RoslynAssert.Valid(Analyzer, Descriptor, code);
    }

    [TestCase("var pair = (stream, File.OpenRead(file));")]
    [TestCase("(Stream?, int) pair = (null, 1);")]
    [TestCase("(Stream, int) pair = default;")]
    public static void TupleLocalElementNotCreatedBefore(string declaration)
    {
        var code = """
            namespace N
            {
                using System.IO;

                public static class C
                {
                    public static void M(Stream stream, string file)
                    {
                        var pair = (stream, File.OpenRead(file));
                        pair.Item1 = File.OpenRead(file);
                        pair.Item1.Dispose();
                    }
                }
            }
            """.AssertReplace("var pair = (stream, File.OpenRead(file));", declaration);
        RoslynAssert.Valid(Analyzer, Descriptor, code);
    }

    [Test]
    public static void TupleLocalElementReassignedWithInjected()
    {
        var code = """
            namespace N
            {
                using System.IO;

                public static class C
                {
                    public static void M(Stream stream, string file)
                    {
                        (Stream, int) pair = (File.OpenRead(file), 1);
                        pair.Item1 = stream;
                    }
                }
            }
            """;
        RoslynAssert.Valid(Analyzer, Descriptor, code);
    }

    [Test]
    public static void TupleLocalOtherElementReassigned()
    {
        var code = """
            namespace N
            {
                using System.IO;

                public static class C
                {
                    public static void M(Stream stream, string file)
                    {
                        var pair = (File.OpenRead(file), stream);
                        pair.Item2 = File.OpenRead(file);
                        pair.Item1.Dispose();
                        pair.Item2.Dispose();
                    }
                }
            }
            """;
        RoslynAssert.Valid(Analyzer, Descriptor, code);
    }

    [Test]
    public static void TupleMemberElementDisposedBeforeReassigning()
    {
        var code = """
            namespace N
            {
                using System;
                using System.IO;

                public sealed class C : IDisposable
                {
                    private (Stream, Stream) pair = (File.OpenRead(string.Empty), File.OpenRead(string.Empty));

                    public void M(string file)
                    {
                        this.pair.Item1?.Dispose();
                        this.pair.Item1 = File.OpenRead(file);
                    }

                    public void Dispose()
                    {
                        this.pair.Item1.Dispose();
                        this.pair.Item2.Dispose();
                    }
                }
            }
            """;
        RoslynAssert.Valid(Analyzer, Descriptor, code);
    }

    [Test]
    public static void TupleMemberElementInjected()
    {
        var code = """
            namespace N
            {
                using System.IO;

                public class C
                {
                    private (Stream, Stream) pair;

                    public C(Stream stream)
                    {
                        this.pair = (stream, File.OpenRead(string.Empty));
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

    [Test]
    public static void TupleMemberElementAssignedInConstructor()
    {
        var code = """
            namespace N
            {
                using System.IO;

                public class C
                {
                    private (Stream?, int) pair;

                    public C(string file)
                    {
                        this.pair.Item1 = File.OpenRead(file);
                    }
                }
            }
            """;
        RoslynAssert.Valid(Analyzer, Descriptor, code);
    }

    [Test]
    public static void TupleMemberElementNotDisposable()
    {
        var code = """
            namespace N
            {
                using System;
                using System.IO;

                public sealed class C : IDisposable
                {
                    private (Stream, int) pair = (File.OpenRead(string.Empty), 1);

                    public void M()
                    {
                        this.pair.Item2 = 2;
                    }

                    public void Dispose()
                    {
                        this.pair.Item1.Dispose();
                    }
                }
            }
            """;
        RoslynAssert.Valid(Analyzer, Descriptor, code);
    }

    [Test]
    public static void TupleMemberElementMixedInjectedAndCreated()
    {
        var code = """
            namespace N
            {
                using System.IO;

                public class C
                {
                    private (Stream, int) pair;

                    public C(Stream stream)
                    {
                        this.pair = (stream, 1);
                    }

                    public void Reset(string file)
                    {
                        this.pair = (File.OpenRead(file), 1);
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

    [Test]
    public static void TupleLocalElementLazy()
    {
        var code = """
            namespace N
            {
                using System.IO;

                public static class C
                {
                    public static void M(string file)
                    {
                        var pair = (File.OpenRead(file), 1);
                        pair.Item1 = pair.Item1 ?? File.OpenRead(file);
                        pair.Item1.Dispose();
                    }
                }
            }
            """;
        RoslynAssert.Valid(Analyzer, Descriptor, code);
    }
}
