namespace IDisposableAnalyzers.Test.IDISP004DoNotIgnoreCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    internal static class CompoundOperator
    {
        private static readonly CreationAnalyzer Analyzer = new();
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP004DoNotIgnoreCreated);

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

        [TestCase("counter += ↓File.OpenRead(string.Empty);")]
        [TestCase("tally += ↓File.OpenRead(string.Empty);")]
        [TestCase("tally = tally + ↓File.OpenRead(string.Empty);")]
        [TestCase("counter.Add(↓File.OpenRead(string.Empty));")]
        public static void CreatedPassedToNonStoringOperator(string statement)
        {
            var code = """
                namespace N;

                using System.IO;

                public static class C
                {
                    public static void M(Counter counter, Tally tally)
                    {
                        counter += ↓File.OpenRead(string.Empty);
                    }
                }
                """.AssertReplace("counter += ↓File.OpenRead(string.Empty);", statement);

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, NonStoringOperatorsCode, code);
        }
    }
}
