namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

// ReSharper disable once UnusedTypeParameter
internal static partial class Valid<T>
{
    [Test]
    public static void ReturnedNullForgiving()
    {
        var code = """
            namespace N
            {
                using System.IO;

                public static class C
                {
                    public static Stream M(string path, bool flag)
                    {
                        var stream = flag ? File.OpenRead(path) : null;
                        return stream!;
                    }
                }
            }
            """;
        RoslynAssert.Valid(Analyzer, code);
    }

    [Test]
    public static void AssignedToFieldNullForgiving()
    {
        var code = """
            namespace N
            {
                using System;
                using System.IO;

                public sealed class C : IDisposable
                {
                    private Stream? stream;

                    public C(string path, bool flag)
                    {
                        var created = flag ? File.OpenRead(path) : null;
                        this.stream = created!;
                    }

                    public void Dispose()
                    {
                        this.stream?.Dispose();
                    }
                }
            }
            """;
        RoslynAssert.Valid(Analyzer, code);
    }

    [Test]
    public static void PassedToWrapperNullForgiving()
    {
        var code = """
            namespace N
            {
                using System.IO;

                public static class C
                {
                    public static string M(string path, bool flag)
                    {
                        var stream = flag ? File.OpenRead(path) : null;
                        using var reader = new StreamReader(stream!);
                        return reader.ReadToEnd();
                    }
                }
            }
            """;
        RoslynAssert.Valid(Analyzer, code);
    }
}
