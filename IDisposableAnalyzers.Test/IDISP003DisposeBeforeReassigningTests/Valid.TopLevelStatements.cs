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
}
