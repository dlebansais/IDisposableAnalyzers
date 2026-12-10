namespace IDisposableAnalyzers.Test.IDISP008DoNotMixInjectedAndCreatedForMemberTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

// ReSharper disable once UnusedTypeParameter
internal partial class Valid<T>
{
    internal static class TupleRebuilt
    {
        [TestCase("this.pair = (this.pair.Item1, this.pair.Item2 + 1);")]
        [TestCase("this.pair = (this.pair.Item1, 0);")]
        public static void FieldElementKeptWhileOtherElementUpdated(string update)
        {
            var code = @"
namespace N
{
    using System;
    using System.IO;

    public sealed class C : IDisposable
    {
        private (Stream Stream, int Count) pair = (File.OpenRead(string.Empty), 0);

        public void Update()
        {
            this.pair = (this.pair.Item1, this.pair.Item2 + 1);
        }

        public void Dispose()
        {
            this.pair.Stream.Dispose();
        }
    }
}".AssertReplace("this.pair = (this.pair.Item1, this.pair.Item2 + 1);", update);

            RoslynAssert.Valid(Analyzer, code);
        }

        [TestCase("this.pair = (this.pair.Current, this.pair.Previous);")]
        [TestCase("var first = this.pair.Item1; this.pair.Item1 = this.pair.Item2; this.pair.Item2 = first;")]
        public static void FieldElementsSwapped(string swap)
        {
            var code = @"
namespace N
{
    using System;
    using System.IO;

    public sealed class C : IDisposable
    {
        private (Stream Previous, Stream Current) pair = (File.OpenRead(string.Empty), File.OpenRead(string.Empty));

        public void Swap()
        {
            this.pair = (this.pair.Current, this.pair.Previous);
        }

        public void Dispose()
        {
            this.pair.Previous.Dispose();
            this.pair.Current.Dispose();
        }
    }
}".AssertReplace("this.pair = (this.pair.Current, this.pair.Previous);", swap);

            RoslynAssert.Valid(Analyzer, code);
        }
    }
}
