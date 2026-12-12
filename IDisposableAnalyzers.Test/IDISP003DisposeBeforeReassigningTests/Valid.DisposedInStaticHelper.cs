namespace IDisposableAnalyzers.Test.IDISP003DisposeBeforeReassigningTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

// ReSharper disable once UnusedTypeParameter
internal static partial class Valid<T>
{
    private const string StaticHelperCode = """
        namespace N;

        using System.IO;

        public sealed class C
        {
            private static Stream? stream;

            public static void Open(string path)
            {
                CALL
                stream = File.OpenRead(path);
            }

            private static void Off()
            {
                BODY
            }

            private static void Nested() => Off();

            private static Stream Opened(string path) => File.OpenRead(path);

            private void InstanceOff() => stream?.Dispose();

            private void Instance(string path)
            {
                this.InstanceOff();
                stream = File.OpenRead(path);
            }
        }
        """;

    [TestCase("Off();", "stream?.Dispose(); stream = null;")]
    [TestCase("Off();", "stream?.Dispose();")]
    [TestCase("Off();", "using (stream) { }")]
    [TestCase("Off();", "C.stream?.Dispose();")]
    [TestCase("C.Off();", "stream?.Dispose(); stream = null;")]
    [TestCase("N.C.Off();", "stream?.Dispose(); stream = null;")]
    [TestCase("Nested();", "stream?.Dispose(); stream = null;")]
    public static void StaticMemberDisposedInHelperBeforeAssign(string call, string body)
    {
        var code = StaticHelperCode.AssertReplace("CALL", call).AssertReplace("BODY", body);

        RoslynAssert.Valid(Analyzer, code);
    }

    [Test]
    public static void StaticMemberOfStaticClassDisposedInHelperBeforeAssign()
    {
        var code = """
            namespace N;

            using System.IO;

            public static class C
            {
                private static Stream? P { get; set; }

                public static void On()
                {
                    Off();
                    P = File.OpenRead("a");
                }

                private static void Off()
                {
                    P?.Dispose();
                    P = null;
                }
            }
            """;

        RoslynAssert.Valid(Analyzer, code);
    }
}
