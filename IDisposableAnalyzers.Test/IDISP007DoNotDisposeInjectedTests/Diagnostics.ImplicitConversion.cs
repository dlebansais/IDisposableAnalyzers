namespace IDisposableAnalyzers.Test.IDISP007DoNotDisposeInjectedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    internal static class ImplicitConversion
    {
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP007DoNotDisposeInjected);

        [TestCase("int")]
        [TestCase("Number")]
        [TestCase("Holder")]
        public static void UsingExistingValue(string type)
        {
            var number = """
                namespace N;

                using System;

                public sealed class Number : IDisposable
                {
                    private static readonly Number Zero = new();

                    public static implicit operator Number(int value) => Zero;

                    public void Dispose()
                    {
                    }
                }
                """;

            var holder = """
                namespace N;

                public sealed class Holder
                {
                    private readonly Number number;

                    public Holder(Number number)
                    {
                        this.number = number;
                    }

                    public static implicit operator Number(Holder holder) => holder.number;
                }
                """;

            var declaration = """
                namespace N;

                public static class C
                {
                    public static void M(int value)
                    {
                        using Number number = ↓value;
                    }
                }
                """.AssertReplace("int value", $"{type} value");

            RoslynAssert.Diagnostics(new LocalDeclarationAnalyzer(), ExpectedDiagnostic, number, holder, declaration);

            var statement = declaration.AssertReplace("using Number number = ↓value;", "using (Number number = ↓value) { }");
            RoslynAssert.Diagnostics(new UsingStatementAnalyzer(), ExpectedDiagnostic, number, holder, statement);
        }
    }
}
