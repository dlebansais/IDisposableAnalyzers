namespace IDisposableAnalyzers.Test.IDISP003DisposeBeforeReassigningTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

// ReSharper disable once UnusedTypeParameter
internal static partial class Valid<T>
{
    [TestCase("if (this.stream is object) { return; } this.stream = File.OpenRead(path);")]
    [TestCase("if (this.stream is object) { this.stream.Dispose(); } this.stream = File.OpenRead(path);")]
    [TestCase("if (this.stream is not object) { this.stream = File.OpenRead(path); }")]
    [TestCase("if (!(this.stream is object)) { this.stream = File.OpenRead(path); }")]
    public static void IsObject(string statement)
    {
        var code = """
            namespace N;

            using System;
            using System.IO;

            public sealed class C : IDisposable
            {
                private FileStream? stream;

                public void M(string path)
                {
                    STATEMENT
                }

                public void Dispose() => this.stream?.Dispose();
            }
            """.AssertReplace("STATEMENT", statement);
        RoslynAssert.Valid(Analyzer, code);
    }
}
