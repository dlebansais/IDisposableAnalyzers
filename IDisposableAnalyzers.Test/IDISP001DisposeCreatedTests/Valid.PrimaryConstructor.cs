namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid<T>
{
    private const string PrimaryConstructorWrapper = """
        namespace N
        {
            using System;
            using System.IO;

            public sealed class Wrapper(Stream stream) : IDisposable
            {
                public void Dispose() => stream.Dispose();
            }
        }
        """;

    [TestCase("public void Dispose() => stream.Dispose();")]
    [TestCase("public void Dispose() => stream?.Dispose();")]
    [TestCase("private readonly Stream inner = stream; public void Dispose() => this.inner.Dispose();")]
    [TestCase("private Stream Inner { get; } = stream; public void Dispose() => this.Inner.Dispose();")]
    public static void LocalReturnedInPrimaryConstructorWrapper(string members)
    {
        var wrapper = PrimaryConstructorWrapper.AssertReplace("public void Dispose() => stream.Dispose();", members);
        var code = """
            namespace N
            {
                using System.IO;

                public class C
                {
                    public Wrapper M()
                    {
                        var stream = File.OpenRead(string.Empty);
                        return new Wrapper(stream);
                    }
                }
            }
            """;
        RoslynAssert.Valid(Analyzer, wrapper, code);
    }

    [TestCase("public void Dispose() => stream.Dispose();")]
    [TestCase("public void Dispose() => stream?.Dispose();")]
    [TestCase("private readonly Stream inner = stream; public void Dispose() => this.inner.Dispose();")]
    [TestCase("private Stream Inner { get; } = stream; public void Dispose() => this.Inner.Dispose();")]
    public static void LocalPassedToPrimaryConstructorWrapperInUsing(string members)
    {
        var wrapper = PrimaryConstructorWrapper.AssertReplace("public void Dispose() => stream.Dispose();", members);
        var code = """
            namespace N
            {
                using System.IO;

                public class C
                {
                    public void M(string fileName)
                    {
                        var stream = File.OpenRead(fileName);
                        using var wrapper = new Wrapper(stream);
                    }
                }
            }
            """;
        RoslynAssert.Valid(Analyzer, wrapper, code);
    }

    [Test]
    public static void LocalPassedToPositionalRecordInUsing()
    {
        var wrapper = """
            namespace N
            {
                using System;
                using System.IO;

                public sealed record Wrapper(Stream Stream) : IDisposable
                {
                    public void Dispose() => this.Stream.Dispose();
                }
            }
            """;
        var code = """
            namespace N
            {
                using System.IO;

                public class C
                {
                    public void M(string fileName)
                    {
                        var stream = File.OpenRead(fileName);
                        using var wrapper = new Wrapper(stream);
                    }
                }
            }
            """;
        RoslynAssert.Valid(Analyzer, wrapper, code);
    }
}
