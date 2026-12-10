namespace IDisposableAnalyzers.Test.IDISP003DisposeBeforeReassigningTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid<T>
{
    [TestCase("this.stream is { } old")]
    [TestCase("stream is { } old")]
    [TestCase("this.stream is Stream old")]
    [TestCase("this.stream is FileStream old")]
    [TestCase("this.stream is not null and { } old")]
    public static void PatternVariableDisposedBeforeAssign(string pattern)
    {
        var code = """
            namespace N
            {
                using System;
                using System.IO;

                public sealed class C : IDisposable
                {
                    private Stream? stream;

                    public void Open(string path)
                    {
                        if (this.stream is { } old)
                        {
                            old.Dispose();
                        }

                        this.stream = File.OpenRead(path);
                    }

                    public void Dispose() => this.stream?.Dispose();
                }
            }
            """.AssertReplace("this.stream is { } old", pattern);
        RoslynAssert.Valid(Analyzer, code);
    }
}
