namespace IDisposableAnalyzers.Test.IDISP007DoNotDisposeInjectedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid<T>
{
    [TestCase("using (stream)")]
    [TestCase("using (C.stream)")]
    [TestCase("using (Stream)")]
    [TestCase("await using (stream.ConfigureAwait(false))")]
    public static void UsingStaticMemberInStaticMethodOfItsType(string statement)
    {
        var code = """
            namespace N;

            using System.IO;
            using System.Threading.Tasks;

            public static class C
            {
                private static FileStream stream = File.OpenRead("a");

                private static FileStream Stream { get; set; } = File.OpenRead("b");

                public static async Task Reopen()
                {
                    using (stream)
                    {
                        await Task.Yield();
                    }

                    stream = File.OpenRead("a");
                    Stream = File.OpenRead("b");
                }

                public static long Length() => stream.Length + Stream.Length;
            }
            """.AssertReplace("using (stream)", statement);

        RoslynAssert.Valid(Analyzer, code);
    }

    [Test]
    public static void UsingStaticFieldOfOuterTypeInStaticMethod()
    {
        var code = """
            namespace N;

            using System.IO;

            public static class C
            {
                private static FileStream? stream;

                public static void On() => stream ??= File.OpenRead("a");

                private static class Nested
                {
                    public static void Off()
                    {
                        using (stream)
                        {
                        }

                        stream = null;
                    }
                }
            }
            """;

        RoslynAssert.Valid(Analyzer, code);
    }
}
