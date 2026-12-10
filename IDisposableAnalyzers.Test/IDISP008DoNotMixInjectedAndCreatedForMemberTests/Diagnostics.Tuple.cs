namespace IDisposableAnalyzers.Test.IDISP008DoNotMixInjectedAndCreatedForMemberTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    internal static class Tuple
    {
        private static readonly FieldAndPropertyDeclarationAnalyzer Analyzer = new();

        [TestCase("pair")]
        [TestCase("(pair.Item1, File.OpenRead(string.Empty))")]
        public static void InjectedAndCreated(string expression)
        {
            var code = @"
namespace N
{
    using System;
    using System.IO;

    public sealed class C : IDisposable
    {
        ↓private readonly (FileStream, FileStream) pair;

        public C()
        {
            this.pair = (File.OpenRead(string.Empty), File.OpenRead(string.Empty));
        }

        public C((FileStream, FileStream) pair)
        {
            this.pair = pair;
        }

        public void Dispose()
        {
            this.pair.Item1.Dispose();
            this.pair.Item2.Dispose();
        }
    }
}".AssertReplace("this.pair = pair;", $"this.pair = {expression};");

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }

        [Test]
        public static void MutableField()
        {
            var code = @"
namespace N
{
    using System;
    using System.IO;

    public sealed class C : IDisposable
    {
        ↓public (FileStream, FileStream) Pair = (File.OpenRead(string.Empty), File.OpenRead(string.Empty));

        public void Dispose()
        {
            this.Pair.Item1.Dispose();
            this.Pair.Item2.Dispose();
        }
    }
}";

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }
    }
}
