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
}
