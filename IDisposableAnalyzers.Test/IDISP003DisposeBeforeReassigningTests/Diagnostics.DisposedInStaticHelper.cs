namespace IDisposableAnalyzers.Test.IDISP003DisposeBeforeReassigningTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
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
                ↓stream = File.OpenRead(path);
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

    [TestCase("", "stream?.Dispose();")]
    [TestCase("Off();", "stream?.Flush();")]
    [TestCase("Off();", "stream?.Dispose(); stream = new MemoryStream();")]
    [TestCase("Off();", "stream?.Dispose(); stream = Opened(string.Empty);")]
    [TestCase("System.Action a = () => Off(); a();", "stream?.Dispose();")]
    public static void StaticHelperDoesNotLeaveMemberDisposed(string call, string body)
    {
        var code = StaticHelperCode.AssertReplace("CALL", call).AssertReplace("BODY", body);

        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
    }

    [Test]
    public static void StaticMemberCreatedInNestedHelper()
    {
        var code = StaticHelperCode.AssertReplace("CALL", "Off();")
                                   .AssertReplace("BODY", "stream?.Dispose(); Create();")
                                   .AssertReplace("private static Stream Opened(string path) => File.OpenRead(path);", "private static void Create() => ↓stream = new MemoryStream();");

        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
    }

    [Test]
    public static void InstanceMemberOfOtherObjectDisposedInStaticHelper()
    {
        var code = """
            namespace N;

            using System;
            using System.IO;

            public sealed class C : IDisposable
            {
                private Stream? stream;

                public void Open(string path, C other)
                {
                    Off(other);
                    ↓this.stream = File.OpenRead(path);
                }

                public void Dispose() => this.stream?.Dispose();

                private static void Off(C c) => c.stream?.Dispose();
            }
            """;

        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
    }

    // The helper disposed the value that the member had before the call, not the one created after it.
    [TestCase("Off(); stream = File.OpenRead(path); ↓stream = File.OpenRead(path);")]
    [TestCase("Off(); stream = File.OpenRead(path); ↓stream = null;")]
    [TestCase("Use(); stream = File.OpenRead(path); ↓stream = null;")]
    [TestCase("Off(); stream = File.OpenRead(path); if (path.Length > 3) { ↓stream = null; }")]
    [TestCase("Off(); try { stream = File.OpenRead(path); stream.ReadByte(); } catch (IOException) { ↓stream = null; }")]
    [TestCase("Off(); try { stream = File.OpenRead(path); stream.ReadByte(); } finally { ↓stream = null; }")]
    public static void StaticMemberCreatedAfterHelper(string statements)
    {
        var code = ReassignedAfterHelperCode.AssertReplace("STATIC", statements).AssertReplace("INSTANCE", string.Empty);

        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
    }

    [TestCase("this.Close(); this.instance = File.OpenRead(path); ↓this.instance = File.OpenRead(path);")]
    [TestCase("this.Close(); try { this.instance = File.OpenRead(path); this.instance.ReadByte(); } catch (IOException) { ↓this.instance = null; }")]
    public static void InstanceMemberCreatedAfterHelper(string statements)
    {
        var code = ReassignedAfterHelperCode.AssertReplace("STATIC", string.Empty).AssertReplace("INSTANCE", statements);

        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
    }
}
