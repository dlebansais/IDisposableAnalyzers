namespace IDisposableAnalyzers.Test.IDISP007DoNotDisposeInjectedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    internal static class StaticMember
    {
        private static readonly UsingStatementAnalyzer Analyzer = new();
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP007DoNotDisposeInjected);

        [Test]
        public static void UsingStaticFieldInInstanceMethod()
        {
            var code = """
                namespace N;

                using System.IO;

                public class C
                {
                    private static readonly FileStream Stream = File.OpenRead("a");

                    public void M()
                    {
                        using (↓Stream)
                        {
                        }
                    }
                }
                """;

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }

        [TestCase("Other.Field")]
        [TestCase("Other.Property")]
        [TestCase("System.Console.Out")]
        public static void UsingStaticMemberOfOtherTypeInStaticMethod(string expression)
        {
            var other = """
                namespace N;

                using System.IO;

                public static class Other
                {
                    public static readonly FileStream Field = File.OpenRead("a");

                    public static FileStream Property { get; } = File.OpenRead("b");
                }
                """;

            var code = """
                namespace N;

                public static class C
                {
                    public static void M()
                    {
                        using (↓Other.Field)
                        {
                        }
                    }
                }
                """.AssertReplace("Other.Field", expression);

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, other, code);
        }

        [Test]
        public static void UsingParameterInStaticMethod()
        {
            var code = """
                namespace N;

                using System.IO;

                public static class C
                {
                    public static void M(FileStream stream)
                    {
                        using (↓stream)
                        {
                        }
                    }
                }
                """;

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }
    }
}
