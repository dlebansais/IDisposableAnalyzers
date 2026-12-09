namespace IDisposableAnalyzers.Test.IDISP004DoNotIgnoreCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    internal static class ExtensionBlock
    {
        private static readonly CreationAnalyzer Analyzer = new();
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP004DoNotIgnoreCreated);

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

        [Test]
        public static void ReturnsReceiverWithoutStoringIt()
        {
            var code = """
                namespace N;

                using System.IO;

                public static class C
                {
                    public static void M()
                    {
                        ↓File.OpenRead(string.Empty).Fluent();
                    }
                }
                """;

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, Extensions, code);
        }
    }
}
