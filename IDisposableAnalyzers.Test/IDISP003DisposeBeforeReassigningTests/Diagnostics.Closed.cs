namespace IDisposableAnalyzers.Test.IDISP003DisposeBeforeReassigningTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    [Test]
    public static void ClosedOnlyAfterReassigning()
    {
        var code = """
            namespace N
            {
                using System;
                using System.IO;

                public sealed class C : IDisposable
                {
                    private Stream? stream;

                    public void Open(string path)
                    {
                        ↓this.stream = File.OpenRead(path);
                        this.stream.Close();
                    }

                    public void Dispose() => this.stream?.Close();
                }
            }
            """;

        RoslynAssert.Diagnostics(new AssignmentAnalyzer(), ExpectedDiagnostic.Create(Descriptors.IDISP003DisposeBeforeReassigning), code);
    }
}
