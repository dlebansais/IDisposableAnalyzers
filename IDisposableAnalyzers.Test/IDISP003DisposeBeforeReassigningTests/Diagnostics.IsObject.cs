namespace IDisposableAnalyzers.Test.IDISP003DisposeBeforeReassigningTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    internal static class IsObject
    {
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP003DisposeBeforeReassigning);

        [TestCase("if (this.stream is object) { ↓this.stream = File.OpenRead(path); }")]
        [TestCase("if (this.stream is not object) { return; } ↓this.stream = File.OpenRead(path);")]
        [TestCase("if (this.stream is object && path.Length > 1) { return; } ↓this.stream = File.OpenRead(path);")]
        public static void Field(string statement)
        {
            var code = """
                namespace N;

                using System;
                using System.IO;

                public sealed class C : IDisposable
                {
                    private FileStream? stream;

                    public void M(string path)
                    {
                        STATEMENT
                    }

                    public void Dispose() => this.stream?.Dispose();
                }
                """.AssertReplace("STATEMENT", statement);
            RoslynAssert.Diagnostics(new AssignmentAnalyzer(), ExpectedDiagnostic, code);
        }
    }
}
