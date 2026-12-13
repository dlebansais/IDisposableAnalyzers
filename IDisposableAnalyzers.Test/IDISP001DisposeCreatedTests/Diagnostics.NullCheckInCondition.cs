namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    internal static class NullCheckInCondition
    {
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP001DisposeCreated);

        // The condition can be false when the local is not null.
        [TestCase("if (stream is not null && flag) { return stream; }")]
        [TestCase("if (flag && stream is not null) { return stream; }")]
        [TestCase("if (stream is null || flag) { return stream; }")]
        [TestCase("if (stream is object && flag) { return stream; }")]
        [TestCase("if (stream is not object) { return stream; }")]
        [TestCase("if (stream is object) { n--; } else { return stream; }")]
        [TestCase("if (flag || n > 10) { return stream; }")]
        [TestCase("if ((stream is not null && flag) || n > 10) { return stream; }")]
        [TestCase("if (!(stream is null || flag)) { return stream; }")]
        [TestCase("if ((stream is not null || flag) && n > 10) { return stream; }")]
        [TestCase("if (stream is not null) { n--; } else { return stream; }")]
        [TestCase("if (stream is null || flag) { n--; } else { return stream; }")]
        [TestCase("if (flag) { n--; } else { return stream; }")]
        [TestCase("if (stream is null) { n--; } else if (flag) { return stream; }")]
        public static void Local(string statement)
        {
            var code = """
                namespace N
                {
                    using System.IO;

                    public class C
                    {
                        public FileStream? M(int n, bool flag)
                        {
                            while (true)
                            {
                                ↓FileStream? stream = TryOpen(n);
                                STATEMENT
                                n++;
                            }
                        }

                        private static FileStream? TryOpen(int n) => n == 3 ? File.OpenRead(string.Empty) : null;
                    }
                }
                """.AssertReplace("STATEMENT", statement);
            RoslynAssert.Diagnostics(new LocalDeclarationAnalyzer(), ExpectedDiagnostic, code);
        }

        // The second value is created after the null check.
        [Test]
        public static void AssignedAfterNullCheck()
        {
            var code = """
                namespace N
                {
                    using System.IO;

                    public class C
                    {
                        public FileStream? M(FileStream? stream)
                        {
                            if (stream is not null || (↓stream = File.OpenRead(string.Empty)).CanWrite)
                            {
                                return stream;
                            }

                            return null;
                        }
                    }
                }
                """;
            RoslynAssert.Diagnostics(new AssignmentAnalyzer(), ExpectedDiagnostic, code);
        }
    }
}
