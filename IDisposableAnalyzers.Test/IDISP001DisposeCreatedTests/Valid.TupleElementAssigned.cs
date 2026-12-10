namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

// ReSharper disable once UnusedTypeParameter
internal static partial class Valid<T>
{
    [TestCase("pair.Item1.Dispose();")]
    [TestCase("pair.Item1?.Dispose();")]
    public static void CreationAssignedToElementDisposed(string dispose)
    {
        var code = """
            namespace N
            {
                public static class C
                {
                    public static void M()
                    {
                        (Disposable?, int) pair = (null, 1);
                        pair.Item1 = new Disposable();
                        pair.Item1.Dispose();
                    }
                }
            }
            """.AssertReplace("pair.Item1.Dispose();", dispose);
        RoslynAssert.Valid(Analyzer, Descriptor, Disposable, code);
    }

    [Test]
    public static void CreationAssignedToElementOfHandedOffTuple()
    {
        var code = """
            namespace N
            {
                public static class C
                {
                    public static (Disposable?, int) M()
                    {
                        (Disposable?, int) pair = (null, 1);
                        pair.Item1 = new Disposable();
                        return pair;
                    }
                }
            }
            """;
        RoslynAssert.Valid(Analyzer, Descriptor, Disposable, code);
    }

    [Test]
    public static void InjectedAssignedToElement()
    {
        var code = """
            namespace N
            {
                public static class C
                {
                    public static void M(Disposable disposable)
                    {
                        (Disposable?, int) pair = (null, 1);
                        pair.Item1 = disposable;
                        pair.Item1.ToString();
                    }
                }
            }
            """;
        RoslynAssert.Valid(Analyzer, Descriptor, Disposable, code);
    }
}
