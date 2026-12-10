namespace IDisposableAnalyzers.Test.IDISP016DoNotUseDisposedInstanceTests;

using Gu.Roslyn.Asserts;
using Microsoft.CodeAnalysis;
using NUnit.Framework;

internal static partial class Valid
{
    private static readonly Settings ConsoleApplication = Settings.Default.WithCompilationOptions(x => x.WithOutputKind(OutputKind.ConsoleApplication));

    [Test]
    public static void TopLevelUsedBeforeDispose()
    {
        var code = """
            using System.IO;

            var stream = File.OpenRead("a.txt");
            System.Console.WriteLine(stream.Length);
            stream.Dispose();
            """;

        RoslynAssert.Valid(Analyzer, Descriptor, code, settings: ConsoleApplication);
    }

    [Test]
    public static void TopLevelReassignedAfterDispose()
    {
        var code = """
            using System.IO;

            var stream = File.OpenRead("a.txt");
            stream.Dispose();
            stream = File.OpenRead("b.txt");
            System.Console.WriteLine(stream.Length);
            stream.Dispose();
            """;

        RoslynAssert.Valid(Analyzer, Descriptor, code, settings: ConsoleApplication);
    }

    [Test]
    public static void TopLevelGotoBeforeDispose()
    {
        var code = """
            using System.IO;

            var stream = File.OpenRead("a.txt");
            start:
            System.Console.WriteLine(stream.Length);
            if (stream.Length > 0)
            {
                return;
            }

            stream.Dispose();
            stream = File.OpenRead("a.txt");
            goto start;
            """;

        RoslynAssert.Valid(Analyzer, Descriptor, code, settings: ConsoleApplication);
    }

    [TestCase("void Print() => System.Console.WriteLine(stream.Length);")]
    [TestCase("void Print() { System.Console.WriteLine(stream.Length); }")]
    public static void TopLevelLocalFunctionCalledBeforeDispose(string localFunction)
    {
        var code = """
            using System.IO;

            var stream = File.OpenRead("a.txt");
            Print();
            stream.Dispose();

            void Print() => System.Console.WriteLine(stream.Length);
            """.AssertReplace("void Print() => System.Console.WriteLine(stream.Length);", localFunction);

        RoslynAssert.Valid(Analyzer, Descriptor, code, settings: ConsoleApplication);
    }
}
