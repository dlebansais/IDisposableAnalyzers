namespace IDisposableAnalyzers.Test.IDISP003DisposeBeforeReassigningTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    internal static class LazyInitializer
    {
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP003DisposeBeforeReassigning);

        // The value that EnsureInitialized assigned is lost.
        [TestCase("LazyInitializer.EnsureInitialized(ref this.stream, Create)")]
        [TestCase("Get(ref this.stream)")]
        public static void AssignedAfter(string call)
        {
            var code = """
                namespace N;

                using System;
                using System.IO;
                using System.Threading;

                public sealed class C : IDisposable
                {
                    private FileStream? stream;
                    private bool isInitialized = false;
                    private object? gate = new();

                    public bool IsInitialized => this.isInitialized && this.gate is not null;

                    public FileStream M() => CALL;

                    public void Reset()
                    {
                        _ = CALL;
                        ↓this.stream = File.OpenRead("c");
                    }

                    public void Dispose() => this.stream?.Dispose();

                    private static FileStream Create() => File.OpenRead("a");

                    private static FileStream Get(ref FileStream? location) => LazyInitializer.EnsureInitialized(ref location, Create);
                }
                """.AssertReplace("CALL", call);
            RoslynAssert.Diagnostics(new AssignmentAnalyzer(), ExpectedDiagnostic, code);
        }
    }
}
