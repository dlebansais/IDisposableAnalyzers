namespace IDisposableAnalyzers.Test.IDISP004DoNotIgnoreCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid
{
    private const string PrimaryConstructorBaseWrapper = """
        namespace N
        {
            using System;
            using System.IO;

            public class Wrapper(Stream stream) : IDisposable
            {
                public void Dispose() => stream.Dispose();
            }
        }
        """;

    private const string ClassicBaseWrapper = """
        namespace N
        {
            using System;
            using System.IO;

            public class Wrapper : IDisposable
            {
                private readonly Stream stream;

                public Wrapper(Stream stream)
                {
                    this.stream = stream;
                }

                public void Dispose() => this.stream.Dispose();
            }
        }
        """;

    [TestCase(PrimaryConstructorBaseWrapper)]
    [TestCase(ClassicBaseWrapper)]
    public static void PrimaryConstructorBaseArgumentOwnedByWrapper(string wrapper)
    {
        var code = """
            namespace N
            {
                using System.IO;

                public sealed class C(string fileName) : Wrapper(File.OpenRead(fileName))
                {
                }
            }
            """;
        RoslynAssert.Valid(Analyzer, wrapper, code);
    }

    [TestCase(PrimaryConstructorBaseWrapper)]
    [TestCase(ClassicBaseWrapper)]
    public static void ConstructorInitializerBaseArgumentOwnedByWrapper(string wrapper)
    {
        var code = """
            namespace N
            {
                using System.IO;

                public sealed class C : Wrapper
                {
                    public C(string fileName)
                        : base(File.OpenRead(fileName))
                    {
                    }
                }
            }
            """;
        RoslynAssert.Valid(Analyzer, wrapper, code);
    }

    [Test]
    public static void ConstructorInitializerThisOwnsArgument()
    {
        var code = """
            namespace N
            {
                using System;
                using System.IO;

                public sealed class C : IDisposable
                {
                    private readonly Stream stream;

                    public C(string fileName)
                        : this(File.OpenRead(fileName))
                    {
                    }

                    private C(Stream stream)
                    {
                        this.stream = stream;
                    }

                    public void Dispose() => this.stream.Dispose();
                }
            }
            """;
        RoslynAssert.Valid(Analyzer, code);
    }

    [Test]
    public static void ConstructorInitializerBaseArgumentOwnedByStreamReader()
    {
        var code = """
            namespace N
            {
                using System.IO;

                public class C : StreamReader
                {
                    public C(string fileName)
                        : base(File.OpenRead(fileName))
                    {
                    }
                }
            }
            """;
        RoslynAssert.Valid(Analyzer, code);
    }

    [Test]
    public static void ConstructorInitializerBaseArgumentStoredInProtectedField()
    {
        var code = """
            namespace N
            {
                using System;
                using System.IO;

                public abstract class B
                {
                    protected B(Stream stream)
                    {
                        this.Stream = stream;
                    }

                    protected Stream Stream { get; }
                }

                public sealed class C : B, IDisposable
                {
                    public C(string fileName)
                        : base(File.OpenRead(fileName))
                    {
                    }

                    public void Dispose() => this.Stream.Dispose();
                }
            }
            """;
        RoslynAssert.Valid(Analyzer, code);
    }
}
