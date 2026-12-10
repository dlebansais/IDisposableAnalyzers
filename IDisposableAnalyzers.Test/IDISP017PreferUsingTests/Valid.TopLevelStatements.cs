namespace IDisposableAnalyzers.Test.IDISP017PreferUsingTests;

using Gu.Roslyn.Asserts;
using Microsoft.CodeAnalysis;
using NUnit.Framework;

internal static partial class Valid
{
    private static readonly Settings ConsoleApplication = Settings.Default.WithCompilationOptions(x => x.WithOutputKind(OutputKind.ConsoleApplication));

    [Test]
    public static void TopLevelReassignedBeforeDispose()
    {
        var code = """
            using System.IO;

            var stream = File.OpenRead("a.txt");
            System.Console.WriteLine(stream.Length);
            stream.Dispose();
            stream = File.OpenRead("b.txt");
            System.Console.WriteLine(stream.Length);
            stream.Dispose();
            """;

        RoslynAssert.Valid(Analyzer, code, settings: ConsoleApplication);
    }

    [Test]
    public static void TopLevelDeclaredInOtherStatement()
    {
        var code = """
            using System.IO;

            var stream = File.OpenRead("a.txt");
            if (stream.Length > 0)
            {
                stream.Dispose();
            }
            """;

        RoslynAssert.Valid(Analyzer, Descriptors.IDISP017PreferUsing, code, settings: ConsoleApplication);
    }
}
