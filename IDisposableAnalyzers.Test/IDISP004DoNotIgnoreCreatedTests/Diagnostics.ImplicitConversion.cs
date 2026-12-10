namespace IDisposableAnalyzers.Test.IDISP004DoNotIgnoreCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    internal static class ImplicitConversion
    {
        private static readonly CreationAnalyzer Analyzer = new();
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP004DoNotIgnoreCreated);

        [Test]
        public static void CreationConvertedToNonDisposableArgument()
        {
            var code = """
                namespace N;

                using System;

                public sealed class Foo : IDisposable
                {
                    public string Name { get; } = string.Empty;

                    public static implicit operator Bar(Foo foo) => new Bar(foo.Name);

                    public void Dispose()
                    {
                    }
                }

                public sealed class Bar
                {
                    public Bar(string name)
                    {
                        this.Name = name;
                    }

                    public string Name { get; }
                }

                public static class C
                {
                    public static string M() => Use(↓new Foo());

                    private static string Use(Bar b) => b.Name;
                }
                """;

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }
    }
}
