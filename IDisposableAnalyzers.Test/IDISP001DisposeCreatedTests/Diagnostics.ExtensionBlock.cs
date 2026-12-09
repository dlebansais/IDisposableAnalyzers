namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    internal static class ExtensionBlock
    {
        private static readonly LocalDeclarationAnalyzer Analyzer = new();
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP001DisposeCreated);

        private const string Extensions = """
            namespace N;

            using System;

            public static class E
            {
                extension<T>(T item)
                    where T : IDisposable
                {
                    public T Fluent() => item;
                }
            }
            """;

        [TestCase("stream.Fluent();")]
        [TestCase("E.Fluent(stream);")]
        public static void LocalPassedToMemberThatReturnsReceiverWithoutStoringIt(string statement)
        {
            var code = """
                namespace N;

                using System.IO;

                public static class C
                {
                    public static void M()
                    {
                        ↓var stream = File.OpenRead(string.Empty);
                        stream.Fluent();
                    }
                }
                """.AssertReplace("stream.Fluent();", statement);

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, Extensions, code);
        }
    }
}
