namespace IDisposableAnalyzers.Test.IDISP002DisposeMemberTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid
{
    [TestCase("public Stream Stream { get => field; } = File.OpenRead(string.Empty);")]
    [TestCase("public Stream Stream { get => field; private set => field = value; } = File.OpenRead(string.Empty);")]
    [TestCase("public Stream Stream { get => field ??= File.OpenRead(string.Empty); }")]
    [TestCase("public Stream Stream => field ??= File.OpenRead(string.Empty);")]
    public static void FieldKeywordPropertyDisposed(string declaration)
    {
        var code = """
            namespace N
            {
                using System;
                using System.IO;

                public sealed class C : IDisposable
                {
                    public Stream Stream { get => field; } = File.OpenRead(string.Empty);

                    public void Dispose()
                    {
                        this.Stream.Dispose();
                    }
                }
            }
            """.AssertReplace("public Stream Stream { get => field; } = File.OpenRead(string.Empty);", declaration);
        RoslynAssert.Valid(Analyzer, code);
    }

    [Test]
    public static void FieldKeywordPropertyAssignedInConstructorAndDisposed()
    {
        var code = """
            namespace N
            {
                using System;
                using System.IO;

                public sealed class C : IDisposable
                {
                    public C()
                    {
                        this.Stream = File.OpenRead(string.Empty);
                    }

                    public Stream Stream { get => field; private set => field = value; }

                    public void Dispose()
                    {
                        this.Stream.Dispose();
                    }
                }
            }
            """;
        RoslynAssert.Valid(Analyzer, code);
    }

    [Test]
    public static void FieldKeywordPropertyInjected()
    {
        var code = """
            namespace N
            {
                using System.IO;

                public sealed class C
                {
                    public C(Stream stream)
                    {
                        this.Stream = stream;
                    }

                    public Stream Stream { get => field; private set => field = value; }
                }
            }
            """;
        RoslynAssert.Valid(Analyzer, code);
    }

    [Test]
    public static void PartialPropertyWithFieldKeywordDisposed()
    {
        var code = """
            namespace N
            {
                using System;
                using System.IO;

                public sealed partial class C : IDisposable
                {
                    public C()
                    {
                        this.Stream = File.OpenRead(string.Empty);
                    }

                    public partial Stream Stream { get; private set; }

                    public void Dispose()
                    {
                        this.Stream.Dispose();
                    }
                }

                public sealed partial class C
                {
                    public partial Stream Stream { get => field; private set => field = value; }
                }
            }
            """;
        RoslynAssert.Valid(Analyzer, code);
    }
}
