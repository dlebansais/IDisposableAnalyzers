namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid<T>
{
    private const string StoringOperatorsCode = """
        namespace N;

        using System;
        using System.Collections.Generic;
        using System.IO;

        public sealed class Bag : IDisposable
        {
            private readonly List<Stream> streams = new();

            public void operator +=(Stream stream)
            {
                this.streams.Add(stream);
            }

            public void Add(Stream stream)
            {
                this.streams.Add(stream);
            }

            public void Dispose()
            {
                foreach (var stream in this.streams)
                {
                    stream.Dispose();
                }
            }
        }

        public sealed class Pile : IDisposable
        {
            private readonly List<Stream> streams = new();

            public static Pile operator +(Pile pile, Stream stream)
            {
                pile.streams.Add(stream);
                return pile;
            }

            public void Dispose()
            {
                foreach (var stream in this.streams)
                {
                    stream.Dispose();
                }
            }
        }
        """;

    [TestCase("bag += stream;")]
    [TestCase("pile += stream;")]
    [TestCase("pile = pile + stream;")]
    [TestCase("bag.Add(stream);")]
    public static void LocalPassedToStoringOperator(string statement)
    {
        var code = """
            namespace N;

            using System.IO;

            public static class C
            {
                public static void M(Bag bag, Pile pile)
                {
                    Stream stream = File.OpenRead(string.Empty);
                    bag += stream;
                }
            }
            """.AssertReplace("bag += stream;", statement);

        RoslynAssert.Valid(Analyzer, Descriptor, StoringOperatorsCode, code);
    }

    [Test]
    public static void InstanceCompoundOperatorOnDisposableLocal()
    {
        var accumulator = """
            namespace N;

            using System;

            public sealed class Accumulator : IDisposable
            {
                public int Total { get; private set; }

                public void operator +=(int value)
                {
                    this.Total += value;
                }

                public void Dispose()
                {
                }
            }
            """;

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

        RoslynAssert.Valid(Analyzer, Descriptor, accumulator, code);
    }
}
