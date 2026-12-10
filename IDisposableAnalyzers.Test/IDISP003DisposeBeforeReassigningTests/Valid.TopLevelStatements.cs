namespace IDisposableAnalyzers.Test.IDISP003DisposeBeforeReassigningTests;

using Gu.Roslyn.Asserts;
using Microsoft.CodeAnalysis;
using NUnit.Framework;

// ReSharper disable once UnusedTypeParameter
internal static partial class Valid<T>
{
    private static readonly Settings ConsoleApplication = Settings.Default.WithCompilationOptions(x => x.WithOutputKind(OutputKind.ConsoleApplication));

    [Test]
    public static void PartialProgramStaticFieldAssignedNextToTopLevelStatements()
    {
        var code = """
            using System.IO;

            Program.Open("a.txt");
            Program.Close();

            internal static partial class Program
            {
                private static Stream? stream;

                internal static void Open(string fileName)
                {
                    stream?.Dispose();
                    stream = File.OpenRead(fileName);
                }

                internal static void Close() => stream?.Dispose();
            }
            """;

        RoslynAssert.Valid(Analyzer, code, settings: ConsoleApplication);
    }

    [TestCase("stream.Dispose(); stream = File.OpenRead(\"b.txt\");")]
    [TestCase("if (stream.Length > 0) { stream.Dispose(); stream = File.OpenRead(\"b.txt\"); }")]
    [TestCase("for (var i = 0; i < 2; i++) { stream.Dispose(); stream = File.OpenRead(\"b.txt\"); }")]
    public static void LocalDisposedThenReassigned(string statement)
    {
        var code = """
            using System.IO;

            var stream = File.OpenRead("a.txt");
            System.Console.WriteLine(stream.Length);
            STATEMENT
            System.Console.WriteLine(stream.Length);
            stream.Dispose();
            """.AssertReplace("STATEMENT", statement);

        RoslynAssert.Valid(Analyzer, code, settings: ConsoleApplication);
    }
}
