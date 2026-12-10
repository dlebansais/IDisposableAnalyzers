namespace IDisposableAnalyzers.Test.IDISP003DisposeBeforeReassigningTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class CodeFix
{
    [TestCase("this.stream?.Flush();")]
    [TestCase("this.stream?.Dispose();\r\n            this.stream = new MemoryStream();")]
    [TestCase("_ = System.Threading.Tasks.Task.Run(() => this.stream?.Dispose());")]
    [TestCase("_ = System.Threading.Tasks.Task.Run(delegate { this.stream?.Dispose(); });")]
    public static void HelperDoesNotLeaveMemberDisposed(string body)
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
                        ↓this.stream = File.OpenRead(path);
                    }

                    public void Close()
                    {
                        this.stream?.Flush();
                    }

                    public void Dispose() => this.stream?.Dispose();
                }
            }
            """.AssertReplace("this.stream?.Flush();", body);
        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
    }
}
