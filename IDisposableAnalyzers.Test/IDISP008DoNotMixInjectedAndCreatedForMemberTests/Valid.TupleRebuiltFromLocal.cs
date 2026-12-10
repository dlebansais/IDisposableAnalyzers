namespace IDisposableAnalyzers.Test.IDISP008DoNotMixInjectedAndCreatedForMemberTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

// ReSharper disable once UnusedTypeParameter
internal partial class Valid<T>
{
    internal static class TupleRebuiltFromLocal
    {
        [TestCase("var p = this.pair; this.pair = (p.Item1, 2);")]
        [TestCase("var p = pair; pair = (p.Item1, p.Item2 + 1);")]
        [TestCase("var p = this.pair; var q = p; this.pair = (q.Item1, 2);")]
        public static void FieldElementKeptThroughLocalCopy(string update)
        {
            var code = @"
namespace N
{
    using System;
    using System.IO;

    public sealed class C : IDisposable
    {
        private (Stream, int) pair = (File.OpenRead(string.Empty), 1);

        public void Update()
        {
            this.pair = (this.pair.Item1, 2);
        }

        public void Dispose()
        {
            this.pair.Item1.Dispose();
        }
    }
}".AssertReplace("this.pair = (this.pair.Item1, 2);", update);

            RoslynAssert.Valid(Analyzer, code);
        }
    }
}
