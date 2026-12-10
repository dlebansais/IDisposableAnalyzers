namespace IDisposableAnalyzers.Test.IDISP003DisposeBeforeReassigningTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid<T>
{
    [TestCase("case Stream old:")]
    [TestCase("case FileStream old:")]
    [TestCase("case { } old:")]
    [TestCase("case Stream old when old.CanRead:")]
    [TestCase("case not null and { } old:")]
    public static void SwitchStatementPatternVariableDisposedBeforeAssign(string label)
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
                        switch (this.stream)
                        {
                            case Stream old:
                                old.Dispose();
                                break;
                        }

                        this.stream = File.OpenRead(path);
                    }

                    public void Dispose() => this.stream?.Dispose();
                }
            }
            """.AssertReplace("case Stream old:", label);
        RoslynAssert.Valid(Analyzer, code);
    }

    [TestCase("{ } old")]
    [TestCase("Stream old")]
    public static void SwitchExpressionPatternVariableDisposedBeforeAssign(string pattern)
    {
        var code = """
            namespace N
            {
                using System;
                using System.IO;
                using System.Threading.Tasks;

                public sealed class C : IAsyncDisposable
                {
                    private Stream? stream;

                    public async Task OpenAsync(string path)
                    {
                        await (this.stream switch
                        {
                            { } old => old.DisposeAsync(),
                            _ => ValueTask.CompletedTask,
                        }).ConfigureAwait(false);

                        this.stream = File.OpenRead(path);
                    }

                    public ValueTask DisposeAsync() => this.stream?.DisposeAsync() ?? ValueTask.CompletedTask;
                }
            }
            """.AssertReplace("{ } old", pattern);
        RoslynAssert.Valid(Analyzer, code);
    }
}
