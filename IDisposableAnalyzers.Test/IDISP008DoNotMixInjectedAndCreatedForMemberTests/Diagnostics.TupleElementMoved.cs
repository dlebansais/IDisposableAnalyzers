namespace IDisposableAnalyzers.Test.IDISP008DoNotMixInjectedAndCreatedForMemberTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    internal static class TupleElementMoved
    {
        private static readonly FieldAndPropertyDeclarationAnalyzer Analyzer = new();

        [TestCase("this.pair = (this.pair.Injected, this.pair.Created);")]
        [TestCase("this.pair.Created = this.pair.Injected;")]
        [TestCase("var injected = this.pair.Injected; this.pair.Created = injected;")]
        public static void InjectedElementMovedIntoCreatedElement(string move)
        {
            var code = @"
namespace N
{
    using System;
    using System.IO;

    public sealed class C : IDisposable
    {
        ↓private (Stream Created, Stream Injected) pair;

        public C(Stream injected)
        {
            this.pair = (File.OpenRead(string.Empty), injected);
        }

        public void Swap()
        {
            this.pair = (this.pair.Injected, this.pair.Created);
        }

        public void Dispose()
        {
            this.pair.Created.Dispose();
        }
    }
}".AssertReplace("this.pair = (this.pair.Injected, this.pair.Created);", move);

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }
    }
}
