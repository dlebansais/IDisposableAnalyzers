namespace IDisposableAnalyzers.Test.IDISP004DoNotIgnoreCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid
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

    [TestCase("bag += File.OpenRead(string.Empty);")]
    [TestCase("pile += File.OpenRead(string.Empty);")]
    [TestCase("pile = pile + File.OpenRead(string.Empty);")]
    [TestCase("bag.Add(File.OpenRead(string.Empty));")]
    public static void CreatedPassedToStoringOperator(string statement)
    {
        var code = """
            namespace N;

            using System.IO;

            public static class C
            {
                public static void M(Bag bag, Pile pile)
                {
                    bag += File.OpenRead(string.Empty);
                }
            }
            """.AssertReplace("bag += File.OpenRead(string.Empty);", statement);

        RoslynAssert.Valid(Analyzer, StoringOperatorsCode, code);
    }
}
