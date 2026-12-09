namespace IDisposableAnalyzers.Test.IDISP007DoNotDisposeInjectedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid<T>
{
    private const string AccumulatorCode = """
        namespace N;

        using System;

        public sealed class Accumulator : IDisposable
        {
            public int Total { get; private set; }

            public void operator +=(int value)
            {
                this.Total += value;
            }

            public void Add(int value)
            {
                this.Total += value;
            }

            public void Dispose()
            {
            }
        }
        """;

    [TestCase("this.accumulator += value;")]
    [TestCase("this.accumulator.Add(value);")]
    public static void InstanceCompoundOperatorOnCreatedField(string statement)
    {
        var code = """
            namespace N;

            using System;

            public sealed class C : IDisposable
            {
                private Accumulator accumulator = new();

                public void Add(int value)
                {
                    this.accumulator += value;
                }

                public void Dispose()
                {
                    this.accumulator.Dispose();
                }
            }
            """.AssertReplace("this.accumulator += value;", statement);

        RoslynAssert.Valid(Analyzer, AccumulatorCode, code);
    }

    [Test]
    public static void InstanceCompoundOperatorOnCreatedLocal()
    {
        var code = """
            namespace N;

            public static class C
            {
                public static int M()
                {
                    Accumulator accumulator = new();
                    try
                    {
                        accumulator += 1;
                        accumulator += 2;
                        return accumulator.Total;
                    }
                    finally
                    {
                        accumulator.Dispose();
                    }
                }
            }
            """;

        RoslynAssert.Valid(Analyzer, AccumulatorCode, code);
    }

    [Test]
    public static void StaticCompoundOperatorOnCreatedField()
    {
        var accumulator = """
            namespace N;

            using System;

            public sealed class Accumulator : IDisposable
            {
                public int Total { get; private set; }

                public static Accumulator operator +(Accumulator accumulator, int value)
                {
                    accumulator.Total += value;
                    return accumulator;
                }

                public void Dispose()
                {
                }
            }
            """;

        var code = """
            namespace N;

            using System;

            public sealed class C : IDisposable
            {
                private Accumulator accumulator = new();

                public void Add(int value)
                {
                    this.accumulator += value;
                }

                public void Dispose()
                {
                    this.accumulator.Dispose();
                }
            }
            """;

        RoslynAssert.Valid(Analyzer, accumulator, code);
    }
}
