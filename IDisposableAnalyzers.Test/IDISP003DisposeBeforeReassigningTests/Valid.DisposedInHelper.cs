namespace IDisposableAnalyzers.Test.IDISP003DisposeBeforeReassigningTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid<T>
{
    [TestCase("this.Close();")]
    [TestCase("Close();")]
    [TestCase("this.Reset();")]
    public static void DisposedInHelperBeforeAssign(string call)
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
                        this.Close();
                        this.stream = File.OpenRead(path);
                    }

                    public void Close()
                    {
                        this.stream?.Dispose();
                        this.stream = null;
                    }

                    public void Dispose() => this.Close();

                    private void Reset() => this.Close();
                }
            }
            """.AssertReplace("this.Close();\r\n            this.stream", $"{call}\r\n            this.stream");
        RoslynAssert.Valid(Analyzer, code);
    }
}
