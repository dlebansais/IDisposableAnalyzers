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

    private const string ReassignedAfterHelperCode = """
        namespace N;

        using System;
        using System.IO;

        public sealed class C : IDisposable
        {
            private static Stream? stream;
            private Stream? instance;

            public static void Open(string path)
            {
                STATIC
            }

            public void OpenInstance(string path)
            {
                INSTANCE
            }

            public void Dispose() => this.instance?.Dispose();

            private static void Off()
            {
                stream?.Dispose();
                stream = null;
            }

            private static void Use()
            {
                using (stream)
                {
                }
            }

            private void Close()
            {
                this.instance?.Dispose();
                this.instance = null;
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

    [TestCase("Off(); stream = File.OpenRead(path); Off(); stream = File.OpenRead(path);")]
    [TestCase("Off(); stream = File.OpenRead(path); stream.Dispose(); stream = null;")]
    [TestCase("Off(); stream = File.OpenRead(path); Use(); stream = null;")]
    [TestCase("Off(); stream = null; stream = File.OpenRead(path);")]
    [TestCase("Off(); try { stream = File.OpenRead(path); stream.ReadByte(); } catch (IOException) { Off(); stream = null; }")]
    [TestCase("if (path.Length > 3) { Off(); stream = File.OpenRead(path); } else { Off(); stream = File.OpenWrite(path); }")]
    [TestCase("foreach (var c in path) { Off(); stream = File.OpenRead(c.ToString()); }")]
    public static void StaticMemberDisposedAgainInHelper(string statements)
    {
        var code = ReassignedAfterHelperCode.AssertReplace("STATIC", statements).AssertReplace("INSTANCE", string.Empty);

        RoslynAssert.Valid(Analyzer, code);
    }

    [TestCase("this.Close(); this.instance = File.OpenRead(path); this.Close(); this.instance = File.OpenRead(path);")]
    [TestCase("while (path.Length > 3) { this.Close(); this.instance = File.OpenRead(path); }")]
    public static void InstanceMemberDisposedAgainInHelper(string statements)
    {
        var code = ReassignedAfterHelperCode.AssertReplace("STATIC", string.Empty).AssertReplace("INSTANCE", statements);

        RoslynAssert.Valid(Analyzer, code);
    }
}
