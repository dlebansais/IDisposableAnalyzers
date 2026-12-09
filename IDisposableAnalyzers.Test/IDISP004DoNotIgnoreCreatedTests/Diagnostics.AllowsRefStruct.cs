namespace IDisposableAnalyzers.Test.IDISP004DoNotIgnoreCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    internal static class AllowsRefStruct
    {
        private static readonly CreationAnalyzer Analyzer = new();
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP004DoNotIgnoreCreated);

        private const string Disposable = """
            namespace N;

            using System;

            public sealed class Disposable : IDisposable
            {
                public void Dispose()
                {
                }
            }
            """;

        private const string RefStructDisposable = """
            namespace N;

            using System;

            public ref struct R : IDisposable
            {
                public void Dispose()
                {
                }
            }
            """;

        [TestCase("where T : IDisposable, new(), allows ref struct", "R")]
        [TestCase("where T : IDisposable, new(), allows ref struct", "Disposable")]
        [TestCase("where T : IDisposable, new()", "Disposable")]
        public static void FactoryResultIgnored(string constraint, string typeArgument)
        {
            var code = """
                namespace N;

                using System;

                public static class C
                {
                    public static T Create<T>()
                        where T : IDisposable, new(), allows ref struct
                        => new T();

                    public static void M()
                    {
                        ↓Create<R>();
                    }
                }
                """.AssertReplace("where T : IDisposable, new(), allows ref struct", constraint)
                   .AssertReplace("Create<R>()", $"Create<{typeArgument}>()");

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, Disposable, RefStructDisposable, code);
        }

        [TestCase("where T : IDisposable, new(), allows ref struct")]
        [TestCase("where T : IDisposable, new()")]
        public static void NewTypeParameterIgnored(string constraint)
        {
            var code = """
                namespace N;

                using System;

                public static class C
                {
                    public static void M<T>()
                        where T : IDisposable, new(), allows ref struct
                    {
                        ↓new T();
                    }
                }
                """.AssertReplace("where T : IDisposable, new(), allows ref struct", constraint);

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }
    }
}
