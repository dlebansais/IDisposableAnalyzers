namespace IDisposableAnalyzers.Test.IDISP026SealAsyncDisposableTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static class Diagnostics
{
    private static readonly ClassDeclarationAnalyzer Analyzer = new();
    private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP026SealAsyncDisposable);

    [Test]
    public static void PartialReportedOnce()
    {
        var part1 = """
            namespace N;

            using System;

            public partial class ↓C : IAsyncDisposable
            {
            }
            """;

        var part2 = """
            namespace N;

            using System.Threading.Tasks;

            public partial class C
            {
                public ValueTask DisposeAsync()
                {
                    return ValueTask.CompletedTask;
                }
            }
            """;
        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, part1, part2);
    }

    [Test]
    public static void ExplicitDisposeAsync()
    {
        var code = """
            namespace N;

            using System;
            using System.Threading.Tasks;

            public class ↓C : IAsyncDisposable
            {
                ValueTask IAsyncDisposable.DisposeAsync() => ValueTask.CompletedTask;
            }
            """;
        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
    }
}
