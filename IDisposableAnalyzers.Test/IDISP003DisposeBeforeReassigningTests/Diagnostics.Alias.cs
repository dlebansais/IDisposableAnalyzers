namespace IDisposableAnalyzers.Test.IDISP003DisposeBeforeReassigningTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    private const string AliasCode = """
        namespace N;

        using System.Collections.Generic;
        using System.IO;

        public static class C
        {
            public static Stream? M(string path, bool b, List<Stream> streams, Stream other)
            {
                if (path.Length > 0)
                {
                    STATEMENTS
                }

                return null;
            }

            private static void Open(string path, out Stream? stream) => stream = File.OpenRead(path);
        }
        """;

    private static readonly AssignmentAnalyzer AliasAnalyzer = new();
    private static readonly ExpectedDiagnostic AliasExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP003DisposeBeforeReassigning);

    // The previous value is only disposed or given away through the assigned local, or not at all.
    [TestCase("var s = File.OpenRead(path); Stream? alias = s; alias.Flush(); ↓alias = null;")]
    [TestCase("Open(path, out var alias); alias?.Flush(); ↓alias = null;")]
    [TestCase("using var s = File.OpenRead(path); Stream? alias = b ? s : File.OpenRead(path); alias.Flush(); ↓alias = null;")]
    [TestCase("Stream? last = null; foreach (var x in path) { var s = File.OpenRead(path); ↓last = s; } return last;")]
    [TestCase("Stream? last = null; foreach (var x in path) { var s = File.OpenRead(path); ↓last = s; } last?.Dispose();")]
    [TestCase("Stream? last = null; foreach (var x in path) { var s = File.OpenRead(path); var t = s; ↓last = t; } return last;")]
    public static void AliasOfLocal(string statements)
    {
        var code = AliasCode.AssertReplace("STATEMENTS", statements);
        RoslynAssert.Diagnostics(AliasAnalyzer, AliasExpectedDiagnostic, code);
    }
}
