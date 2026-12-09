namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    internal static class CompoundOperator
    {
        private static readonly LocalDeclarationAnalyzer Analyzer = new();
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP001DisposeCreated);

        private const string NonStoringOperatorsCode = """
            namespace N;

            using System.IO;

            public sealed class Counter
            {
                public int Count { get; private set; }

                public void operator +=(Stream stream)
                {
                    this.Count += stream.ReadByte();
                }

                public void Add(Stream stream)
                {
                    this.Count += stream.ReadByte();
                }
            }

            public sealed class Tally
            {
                public int Count { get; private set; }

                public static Tally operator +(Tally tally, Stream stream)
                {
                    tally.Count += stream.ReadByte();
                    return tally;
                }
            }
            """;

        [TestCase("counter += stream;")]
        [TestCase("tally += stream;")]
        [TestCase("tally = tally + stream;")]
        [TestCase("counter.Add(stream);")]
        public static void LocalPassedToNonStoringOperator(string statement)
        {
            var code = """
                namespace N;

                using System.IO;

                public static class C
                {
                    public static void M(Counter counter, Tally tally)
                    {
                        ↓Stream stream = File.OpenRead(string.Empty);
                        counter += stream;
                    }
                }
                """.AssertReplace("counter += stream;", statement);

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, NonStoringOperatorsCode, code);
        }
    }
}
