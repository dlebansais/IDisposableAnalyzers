namespace IDisposableAnalyzers.Test.IDISP003DisposeBeforeReassigningTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class CodeFix
{
    [Test]
    public static void LocalAssignedInLocalFunctionDeclaredAfterDispose()
    {
        var before = """
            namespace N;

            using System;
            using System.IO;

            public static class C
            {
                public static void M()
                {
                    var stream = File.OpenRead("a");
                    Console.WriteLine(stream.Length);
                    Reset();
                    stream.Dispose();

                    void Reset()
                    {
                        ↓stream = File.OpenRead("b");
                    }
                }
            }
            """;

        var after = """
            namespace N;

            using System;
            using System.IO;

            public static class C
            {
                public static void M()
                {
                    var stream = File.OpenRead("a");
                    Console.WriteLine(stream.Length);
                    Reset();
                    stream.Dispose();

                    void Reset()
                    {
                        stream?.Dispose();
                        stream = File.OpenRead("b");
                    }
                }
            }
            """;

        RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
    }
}
