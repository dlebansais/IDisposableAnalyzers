namespace IDisposableAnalyzers.Test.IDISP003DisposeBeforeReassigningTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    private const string UsingExpressionCode = """
        namespace N;

        using System;
        using System.IO;
        using System.Threading.Tasks;

        public sealed class C : IDisposable
        {
            private Stream? stream;

            public void Open(string path)
            {
                this.stream?.Dispose();
                this.stream = File.OpenRead(path);
            }

            public async Task M(string path, bool b, C other)
            {
                await Task.Yield();
                STATEMENTS
            }

            public void Dispose() => this.stream?.Dispose();

            private void Close()
            {
                using (this.stream) { HELPER }
            }

            private static bool TryOpen(string path, out Stream result)
            {
                result = File.OpenRead(path);
                return true;
            }
        }
        """;

    // The using statement disposes another value, or runs after the assignment.
    [TestCase("using (File.OpenRead(path)) { } ↓this.stream = null;")]
    [TestCase("using (other.stream) { } ↓this.stream = null;")]
    [TestCase("using (this.stream) { } this.stream = File.OpenRead(path); ↓this.stream = null;")]
    [TestCase("using (this.stream) { this.stream = File.OpenRead(path); } ↓this.stream = null;")]
    [TestCase("using (this.stream) { this.stream = File.OpenRead(path); ↓this.stream = null; }")]
    [TestCase("↓this.stream = null; using (this.stream) { }")]
    [TestCase("Action a = () => { using (this.stream) { } }; ↓this.stream = null; a();")]
    [TestCase("using (var reader = new StreamReader(this.stream!, leaveOpen: true)) { } ↓this.stream = null;")]
    public static void MemberNotDisposedByUsingExpression(string statements)
    {
        var code = UsingExpressionCode.AssertReplace("STATEMENTS", statements).AssertReplace("HELPER", string.Empty);

        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
    }

    [Test]
    public static void MemberDisposedByUsingExpressionAndCreatedInHelper()
    {
        var code = UsingExpressionCode.AssertReplace("STATEMENTS", "this.Close(); ↓this.stream = null;").AssertReplace("HELPER", "this.stream = new MemoryStream();");

        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
    }
}
