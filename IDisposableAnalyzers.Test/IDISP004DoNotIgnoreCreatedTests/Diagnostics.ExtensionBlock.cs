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

        private const string ClassicExtensions = """
            namespace N;

            using System;

            public static class E
            {
                public static T Fluent<T>(this T item)
                    where T : IDisposable
                    => item;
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

        [TestCase("E.Fluent(↓File.OpenRead(string.Empty));")]
        [TestCase("_ = E.Fluent(↓File.OpenRead(string.Empty));")]
        public static void StaticFormReturnsReceiverWithoutStoringIt(string statement)
        {
            var code = """
                namespace N;

                using System.IO;

                public static class C
                {
                    public static void M()
                    {
                        E.Fluent(↓File.OpenRead(string.Empty));
                    }
                }
                """.AssertReplace("E.Fluent(↓File.OpenRead(string.Empty));", statement);

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, Extensions, code);
            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, ClassicExtensions, code);
        }
    }
}
