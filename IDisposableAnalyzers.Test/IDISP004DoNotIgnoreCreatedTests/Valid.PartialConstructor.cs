namespace IDisposableAnalyzers.Test.IDISP004DoNotIgnoreCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid
{
    private const string WrapperCreation = """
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

    [TestCase("this.stream = stream;")]
    [TestCase("this.stream = stream ?? throw new System.ArgumentNullException(nameof(stream));")]
    public static void PartialConstructorOwnsArgument(string statement)
    {
        var wrapper = """
            namespace N
            {
                using System;
                using System.IO;

                public sealed partial class Wrapper : IDisposable
                {
                    private readonly Stream stream;

                    public partial Wrapper(Stream stream);

                    public void Dispose() => this.stream.Dispose();
                }

                public sealed partial class Wrapper
                {
                    public partial Wrapper(Stream stream)
                    {
                        this.stream = stream;
                    }
                }
            }
            """.AssertReplace("this.stream = stream;", statement);
        RoslynAssert.Valid(Analyzer, wrapper, WrapperCreation);
    }

    [Test]
    public static void PartialConstructorWithExpressionBodyOwnsArgument()
    {
        var wrapper = """
            namespace N
            {
                using System;
                using System.IO;

                public sealed partial class Wrapper : IDisposable
                {
                    private readonly Stream stream;

                    public partial Wrapper(Stream stream);

                    public void Dispose() => this.stream.Dispose();
                }

                public sealed partial class Wrapper
                {
                    public partial Wrapper(Stream stream) => this.stream = stream;
                }
            }
            """;
        RoslynAssert.Valid(Analyzer, wrapper, WrapperCreation);
    }

    [Test]
    public static void ConstructorInOtherPartOwnsArgument()
    {
        var wrapper = """
            namespace N
            {
                using System;
                using System.IO;

                public sealed partial class Wrapper : IDisposable
                {
                    private readonly Stream stream;

                    public void Dispose() => this.stream.Dispose();
                }

                public sealed partial class Wrapper
                {
                    public Wrapper(Stream stream)
                    {
                        this.stream = stream;
                    }
                }
            }
            """;
        RoslynAssert.Valid(Analyzer, wrapper, WrapperCreation);
    }
}
