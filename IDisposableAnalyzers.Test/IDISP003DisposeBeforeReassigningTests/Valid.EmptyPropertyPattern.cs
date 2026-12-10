namespace IDisposableAnalyzers.Test.IDISP003DisposeBeforeReassigningTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

// ReSharper disable once UnusedTypeParameter
internal static partial class Valid<T>
{
    [TestCase("this.stream is { }")]
    [TestCase("this.stream is { } existing")]
    [TestCase("file == null || this.stream is { }")]
    public static void WhenEmptyPropertyPatternGuardClauseReturnsBefore(string notNullCheck)
    {
        var code = @"
namespace N
{
    using System;
    using System.IO;

    public sealed class C : IDisposable
    {
        private Stream? stream;

        public void Open(string file)
        {
            if (this.stream is { })
            {
                return;
            }

            this.stream = File.OpenRead(file);
        }

        public void Dispose()
        {
            this.stream?.Dispose();
        }
    }
}".AssertReplace("this.stream is { }", notNullCheck);
        RoslynAssert.Valid(Analyzer, DisposableCode, code);
    }
}
