namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid<T>
{
    // The wrapper owns the stream, and the type that receives the stream disposes the wrapper.
    [TestCase("this.writer = new StreamWriter(stream);")]
    [TestCase("writer = new StreamWriter(stream);")]
    [TestCase("this.writer = new StreamWriter(new BufferedStream(stream));")]
    [TestCase("var local = new StreamWriter(stream); this.writer = local;")]
    [TestCase("this.writer = new StreamWriter(stream, leaveOpen: false);")]
    [TestCase("this.writer = Wrap(stream);")]
    [TestCase("this.inner = new Inner(new StreamWriter(stream));")]
    public static void WrappedInDisposedMember(string statement)
    {
        foreach (var type in new[] { "Wrapper", "Derived", "Primary", "DerivedWithWrapper" })
        {
            WrappedInDisposedMember(statement, type);
        }
    }

    private static void WrappedInDisposedMember(string statement, string type)
    {
        var wrapper = """
            namespace N
            {
                using System;
                using System.IO;

                public class Wrapper : IDisposable
                {
                    private readonly StreamWriter writer = StreamWriter.Null;
                    private readonly StreamWriter notDisposed = StreamWriter.Null;
                    private readonly Inner? inner = null;

                    public Wrapper(Stream stream)
                    {
                        STATEMENT
                    }

                    public StreamWriter NotDisposed => this.notDisposed;

                    public void Dispose()
                    {
                        this.writer.Dispose();
                        this.inner?.Dispose();
                    }

                    private static StreamWriter Wrap(Stream stream) => new StreamWriter(stream);
                }

                public sealed class Inner : IDisposable
                {
                    private readonly StreamWriter writer;

                    public Inner(StreamWriter writer)
                    {
                        this.writer = writer;
                    }

                    public void Dispose() => this.writer.Dispose();
                }

                public sealed class Primary(Stream stream) : Wrapper(stream);

                public sealed class DerivedWithWrapper : Wrapper
                {
                    public DerivedWithWrapper(Stream stream)
                        : base(new BufferedStream(stream))
                    {
                    }
                }

                public sealed class Derived : Wrapper
                {
                    public Derived(Stream stream)
                        : base(stream)
                    {
                    }
                }
            }
            """.AssertReplace("STATEMENT", statement);

        var code = """
            namespace N
            {
                using System.IO;

                public static class C
                {
                    public static Wrapper Returned(string path)
                    {
                        var stream = File.OpenRead(path);
                        return new TYPE(stream);
                    }
                }
            }
            """.AssertReplace("TYPE", type);

        var local = """
            namespace N
            {
                using System.IO;

                public static class C
                {
                    public static void Local(string path)
                    {
                        var stream = File.OpenRead(path);
                        using var wrapper = new TYPE(stream);
                        wrapper.NotDisposed.Flush();
                    }
                }
            }
            """.AssertReplace("TYPE", type);

        RoslynAssert.Valid(Analyzer, wrapper, code);
        RoslynAssert.Valid(Analyzer, wrapper, local);
    }
}
