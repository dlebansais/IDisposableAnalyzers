namespace IDisposableAnalyzers.Test.IDISP016DoNotUseDisposedInstanceTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    internal static class DeclaredWithUsing
    {
        private static readonly DisposeCallAnalyzer Analyzer = new();
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP016DoNotUseDisposedInstance);

        [TestCase("using var server = File.OpenRead(string.Empty); ↓server.Dispose(); server.ReadByte();")]
        [TestCase("using (var server = File.OpenRead(string.Empty)) { ↓server.Dispose(); server.ReadByte(); }")]
        public static void UsedAfterEarlyDispose(string statements)
        {
            var code = """
                namespace N
                {
                    using System.IO;

                    public class C
                    {
                        public void M()
                        {
                            STATEMENTS
                        }
                    }
                }
                """.AssertReplace("STATEMENTS", statements);
            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }
    }
}
