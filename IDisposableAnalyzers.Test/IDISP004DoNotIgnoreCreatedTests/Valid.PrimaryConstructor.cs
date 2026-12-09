namespace IDisposableAnalyzers.Test.IDISP004DoNotIgnoreCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid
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
    [TestCase("public Stream Inner { get; } = stream; public void Dispose() { }")]
    public static void PrimaryConstructorOwnsArgument(string members)
    {
        var wrapper = PrimaryConstructorWrapper.AssertReplace("public void Dispose() => stream.Dispose();", members);
        var code = """
            namespace N
            {
                using System.IO;

                public sealed class C
                {
                    public void M(string fileName)
                    {
                        using var wrapper = new Wrapper(File.OpenRead(fileName));
                    }
                }
            }
            """;
        RoslynAssert.Valid(Analyzer, wrapper, code);
    }

    [TestCase("public void Dispose() => this.Stream.Dispose();")]
    [TestCase("public void Dispose() { }")]
    public static void PositionalRecordOwnsArgument(string members)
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
            """.AssertReplace("public void Dispose() => this.Stream.Dispose();", members);
        var code = """
            namespace N
            {
                using System.IO;

                public sealed class C
                {
                    public void M(string fileName)
                    {
                        using var wrapper = new Wrapper(File.OpenRead(fileName));
                    }
                }
            }
            """;
        RoslynAssert.Valid(Analyzer, wrapper, code);
    }

    [Test]
    public static void PrimaryConstructorBaseArgumentOwnedByStreamReader()
    {
        var code = """
            namespace N
            {
                using System.IO;

                public class C(string fileName) : StreamReader(File.OpenRead(fileName))
                {
                }
            }
            """;
        RoslynAssert.Valid(Analyzer, code);
    }
}
