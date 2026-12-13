namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    private const string MovedCode = """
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
        }
        """;

    private static readonly LocalDeclarationAnalyzer MovedDeclarationAnalyzer = new();
    private static readonly AssignmentAnalyzer MovedAssignmentAnalyzer = new();
    private static readonly ExpectedDiagnostic MovedExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP001DisposeCreated);

    // The local that gets the instance does not handle it, or handles another one.
    [TestCase("↓var s = File.OpenRead(path); Stream r; r = s; r.Flush();")]
    [TestCase("↓var s = File.OpenRead(path); Stream r = other; r.Dispose(); r = s; r.Flush();")]
    [TestCase("↓var s = File.OpenRead(path); Stream r; r = s; r.Flush(); r = other; return r;")]
    [TestCase("↓var s = File.OpenRead(path); Stream? r = null; if (b) { r = s; } return r;")]
    [TestCase("↓var s = File.OpenRead(path); Stream? r = other; r ??= s; return r;")]
    [TestCase("↓var s = File.OpenRead(path); Stream r; Stream t; r = s; t = r; t.Flush();")]
    [TestCase("Stream? last = null; foreach (var x in path) { ↓var s = File.OpenRead(path); last?.Dispose(); last = s; }")]
    public static void LocalMovedToLocalDeclaration(string statements)
    {
        var code = MovedCode.AssertReplace("STATEMENTS", statements);
        RoslynAssert.Diagnostics(MovedDeclarationAnalyzer, MovedExpectedDiagnostic, code);
    }

    [TestCase("Stream s; ↓s = File.OpenRead(path); Stream r; ↓r = s; r.Flush();")]
    [TestCase("var s = File.OpenRead(path); Stream r; ↓r = s; if (b) { r.Dispose(); }")]
    public static void LocalMovedToLocalAssignment(string statements)
    {
        var code = MovedCode.AssertReplace("STATEMENTS", statements);
        RoslynAssert.Diagnostics(MovedAssignmentAnalyzer, MovedExpectedDiagnostic, code);
    }
}
