namespace IDisposableAnalyzers.Test.IDISP025SealDisposableTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static class Diagnostics
{
    private static readonly ClassDeclarationAnalyzer Analyzer = new();
    private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP025SealDisposable);

    [Test]
    public static void PartialReportedOnce()
    {
        var part1 = """
            namespace N;

            using System;

            public partial class ↓C : IDisposable
            {
            }
            """;

        var part2 = """
            namespace N;

            public partial class C
            {
                public void Dispose()
                {
                }
            }
            """;
        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, part1, part2);
    }

    [Test]
    public static void PartialReportedOnceOnPartWithBaseList()
    {
        var part1 = """
            namespace N;

            public partial class C
            {
                public void Dispose()
                {
                }
            }
            """;

        var part2 = """
            namespace N;

            using System;

            public partial class ↓C : IDisposable
            {
            }
            """;
        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, part1, part2);
    }
}
