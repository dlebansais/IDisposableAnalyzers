namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    internal static class AllowsRefStruct
    {
        private static readonly LocalDeclarationAnalyzer Analyzer = new();
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP001DisposeCreated);

        [TestCase("where T : IDisposable, new(), allows ref struct")]
        [TestCase("where T : IDisposable, new()")]
        public static void NewTypeParameterNotDisposed(string constraint)
        {
            var code = """
                namespace N;

                using System;

                public static class C
                {
                    public static void M<T>()
                        where T : IDisposable, new(), allows ref struct
                    {
                        ↓var t = new T();
                    }
                }
                """.AssertReplace("where T : IDisposable, new(), allows ref struct", constraint);

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }

        [Test]
        public static void NewTypeParameterWithDerivedInterfaceConstraintNotDisposed()
        {
            var code = """
                namespace N;

                using System;

                public interface IResource : IDisposable
                {
                }

                public static class C
                {
                    public static void M<T>()
                        where T : IResource, new(), allows ref struct
                    {
                        ↓var t = new T();
                    }
                }
                """;

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }
    }
}
