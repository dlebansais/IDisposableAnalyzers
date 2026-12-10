namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    internal static class TargetTyped
    {
        private static readonly LocalDeclarationAnalyzer Analyzer = new();
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP001DisposeCreated);

        [TestCase("flag ? new MemoryStream() : File.OpenRead(\"a.txt\")")]
        [TestCase("flag ? File.OpenRead(\"a.txt\") : new MemoryStream()")]
        [TestCase("flag switch { true => new MemoryStream(), false => File.OpenRead(\"a.txt\") }")]
        [TestCase("flag switch { true => File.OpenRead(\"a.txt\"), false => new MemoryStream() }")]
        public static void LocalInitializedWithTargetTypedExpression(string expression)
        {
            var code = """
                namespace N
                {
                    using System.IO;

                    public static class C
                    {
                        public static long M(bool flag)
                        {
                            ↓Stream stream = flag ? new MemoryStream() : File.OpenRead("a.txt");
                            return stream.Length;
                        }
                    }
                }
                """.AssertReplace("flag ? new MemoryStream() : File.OpenRead(\"a.txt\")", expression);
            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }
    }
}
