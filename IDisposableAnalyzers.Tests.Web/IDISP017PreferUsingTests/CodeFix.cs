namespace IDisposableAnalyzers.Tests.Web.IDISP017PreferUsingTests;

using Gu.Roslyn.Asserts;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.Diagnostics;
using NUnit.Framework;

internal static class CodeFix
{
    private const string AsyncDisposableCode = """
        namespace N;

        using System;
        using System.IO;
        using System.Threading.Tasks;

        public sealed class C : IAsyncDisposable
        {
            private readonly IAsyncDisposable disposable = File.OpenRead(string.Empty);

            public async ValueTask DisposeAsync()
            {
                await this.disposable.DisposeAsync().ConfigureAwait(false);
            }
        }
        """;

    private static readonly DiagnosticAnalyzer Analyzer = new DisposeCallAnalyzer();
    private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP017PreferUsing);
    private static readonly CodeFixProvider Fix = new AddUsingFix();

    // Issue 204 was fixed upstream by never reporting an awaited DisposeAsync, as a plain using could not replace it. An await using can.
    [Test]
    public static void Issue204DisposeAsync()
    {
        var before = """
            namespace N;

            using System.Threading.Tasks;

            public static class Issue204
            {
                public static async ValueTask M()
                {
                    var c = new C();
                    try
                    {
                        _ = c.GetHashCode();
                    }
                    finally
                    {
                        await ↓c.DisposeAsync();
                    }
                }
            }
            """;

        var after = """
            namespace N;

            using System.Threading.Tasks;

            public static class Issue204
            {
                public static async ValueTask M()
                {
                    await using (var c = new C())
                    {
                        _ = c.GetHashCode();
                    }
                }
            }
            """;
        RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, [AsyncDisposableCode, before], after);
    }

    [Test]
    public static void Issue204DisposeAsyncConfigureAwait()
    {
        var before = """
            namespace N;

            using System.Threading.Tasks;

            public static class Issue204
            {
                public static async ValueTask M()
                {
                    var c = new C();
                    try
                    {
                        _ = c.GetHashCode();
                    }
                    finally
                    {
                        await ↓c.DisposeAsync().ConfigureAwait(false);
                    }
                }
            }
            """;

        var after = """
            namespace N;

            using System.Threading.Tasks;

            public static class Issue204
            {
                public static async ValueTask M()
                {
                    var c = new C();
                    await using (c.ConfigureAwait(false))
                    {
                        _ = c.GetHashCode();
                    }
                }
            }
            """;
        RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, [AsyncDisposableCode, before], after);
    }
}
