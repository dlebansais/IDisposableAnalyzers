namespace IDisposableAnalyzers.Test.IDISP006ImplementIDisposableTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid
{
    internal static class Tuple
    {
        [TestCase("(FileStream, FileStream)", "(stream1, stream2)")]
        [TestCase("Tuple<FileStream, FileStream>", "Tuple.Create(stream1, stream2)")]
        [TestCase("(int, string)", "(1, stream1.Name)")]
        public static void InjectedOrNotDisposable(string type, string expression)
        {
            var code = @"
namespace N
{
    using System;
    using System.IO;

    public sealed class C
    {
        public C(FileStream stream1, FileStream stream2)
        {
            this.Pair = (stream1, stream2);
        }

        public (FileStream, FileStream) Pair { get; }

        public Type M() => typeof(Tuple<,>);
    }
}".AssertReplace("(FileStream, FileStream) Pair", $"{type} Pair")
  .AssertReplace("(stream1, stream2);", $"{expression};");

            RoslynAssert.Valid(Analyzer, code);
        }
    }
}
