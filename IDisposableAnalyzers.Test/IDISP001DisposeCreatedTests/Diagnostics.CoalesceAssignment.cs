namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    private const string CoalesceCode = """
        namespace N;

        using System;
        using System.Collections.Generic;
        using System.IO;

        public static class C
        {
            public static Stream? M(string path, bool b, List<Stream> streams, Stream? stream = null)
            {
                if (path.Length > 0)
                {
                    STATEMENTS
                }

                return null;
            }

            private static void Use(Func<Stream> create) => Console.WriteLine(create);
        }
        """;

    private static readonly AssignmentAnalyzer CoalesceAnalyzer = new();
    private static readonly ExpectedDiagnostic CoalesceExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP001DisposeCreated);

    [TestCase("↓stream ??= File.OpenRead(path); stream.Flush();")]
    [TestCase("↓stream ??= b ? File.OpenRead(path) : streams[0]; stream.Flush();")]
    [TestCase("Stream? local = null; ↓local ??= File.OpenRead(path); local.Flush();")]
    [TestCase("(↓stream ??= File.OpenRead(path)).Flush();")]
    [TestCase("var file = File.OpenRead(path); ↓stream ??= file; stream.Flush();")]
    public static void CoalesceAssignment(string statements)
    {
        var code = CoalesceCode.AssertReplace("STATEMENTS", statements);
        RoslynAssert.Diagnostics(CoalesceAnalyzer, CoalesceExpectedDiagnostic, code);
    }
}
