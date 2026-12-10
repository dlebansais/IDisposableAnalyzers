namespace IDisposableAnalyzers.Test.IDISP008DoNotMixInjectedAndCreatedForMemberTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    internal static class TupleElementAssigned
    {
        private static readonly FieldAndPropertyDeclarationAnalyzer Analyzer = new();

        [TestCase("this.pair.Item1 = stream;")]
        [TestCase("this.pair = (stream, 1);")]
        public static void FieldElementInjectedAndCreated(string injection)
        {
            var code = @"
namespace N
{
    using System;
    using System.IO;

    public sealed class C : IDisposable
    {
        ↓private (Stream?, int) pair;

        public void Set(Stream stream)
        {
            this.pair.Item1 = stream;
        }

        public void Create(string file)
        {
            this.pair.Item1 = File.OpenRead(file);
        }

        public void Dispose()
        {
            this.pair.Item1?.Dispose();
        }
    }
}".AssertReplace("this.pair.Item1 = stream;", injection);

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }
    }
}
