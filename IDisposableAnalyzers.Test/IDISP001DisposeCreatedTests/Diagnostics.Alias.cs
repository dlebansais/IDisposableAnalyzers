namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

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

    private static readonly LocalDeclarationAnalyzer AliasDeclarationAnalyzer = new();
    private static readonly AssignmentAnalyzer AliasAssignmentAnalyzer = new();
    private static readonly ExpectedDiagnostic AliasExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP001DisposeCreated);

    // Nothing disposes the instance, or the first local disposes another one.
    [TestCase("↓var s = File.OpenRead(path); ↓Stream alias = s; alias.Flush();")]
    [TestCase("using var s = File.OpenRead(path); ↓Stream alias = b ? s : File.OpenRead(path); alias.Flush();")]
    [TestCase("using var s = File.OpenRead(path); ↓var reader = new StreamReader(s); reader.Read();")]
    [TestCase("↓var s = File.OpenRead(path); using var t = File.OpenRead(path); ↓var alias = b ? s : t; alias.Flush();")]
    [TestCase("var s = File.OpenRead(path); ↓Stream alias = s; alias.Flush(); s = File.OpenRead(path); s.Dispose();")]
    [TestCase("var s = File.OpenRead(path); s.Dispose(); s = File.OpenRead(path); ↓Stream alias = s; alias.Flush();")]
    [TestCase("↓var s = File.OpenRead(path); ↓Stream alias = s; alias.Flush(); if (b) { s.Dispose(); }")]
    public static void AliasDeclaration(string statements)
    {
        var code = AliasCode.AssertReplace("STATEMENTS", statements);
        RoslynAssert.Diagnostics(AliasDeclarationAnalyzer, AliasExpectedDiagnostic, code);
    }

    [TestCase("var s = File.OpenRead(path); Stream alias; ↓alias = s; alias.Flush();")]
    [TestCase("using var s = File.OpenRead(path); Stream alias; ↓alias = b ? s : File.OpenRead(path); alias.Flush();")]
    [TestCase("var s = File.OpenRead(path); Stream alias; ↓alias = s; alias.Flush(); s = null; s?.Dispose();")]
    public static void AliasAssignment(string statements)
    {
        var code = AliasCode.AssertReplace("STATEMENTS", statements);
        RoslynAssert.Diagnostics(AliasAssignmentAnalyzer, AliasExpectedDiagnostic, code);
    }
}
