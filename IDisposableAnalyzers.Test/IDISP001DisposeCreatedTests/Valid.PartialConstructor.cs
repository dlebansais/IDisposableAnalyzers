namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid<T>
{
    private const string PartialConstructorWrapper = """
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
        """;

    [Test]
    public static void LocalPassedToPartialConstructorWrapperInUsing()
    {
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
        RoslynAssert.Valid(Analyzer, PartialConstructorWrapper, code);
    }

    [Test]
    public static void LocalReturnedInPartialConstructorWrapper()
    {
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
        RoslynAssert.Valid(Analyzer, PartialConstructorWrapper, code);
    }
}
