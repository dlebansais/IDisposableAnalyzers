namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    // The consumer gets something else than the value.
    [TestCase("Channel<long> x", "↓var s = File.OpenRead(path); await x.Writer.WriteAsync(s.Length);")]
    [TestCase("Channel<Stream> x", "↓var s = File.OpenRead(path); await x.Writer.WaitToWriteAsync(); s.Flush();")]
    [TestCase("Channel<Stream> x", "↓var s = File.OpenRead(path); if (!x.Writer.TryWrite(s)) { s.Flush(); }")]
    [TestCase("TaskCompletionSource<StreamReader> x", "↓var s = File.OpenRead(path); x.SetResult(new StreamReader(s, leaveOpen: true));")]
    [TestCase("PriorityQueue<string, int> x", "↓var s = File.OpenRead(path); x.Enqueue(s.Name, s.ReadByte());")]
    [TestCase("LinkedList<Stream> x", "↓var s = File.OpenRead(path); x.Remove(s);")]
    [TestCase("List<Stream> x", "↓var s = new BlockingCollection<Stream>(); x.AddRange(s);")]
    [TestCase("List<int> x", "↓var s = File.OpenRead(path); x.Add(new KeyValuePair<int, Stream>(1, s).Key);")]
    public static void NotGivenToConsumer(string parameter, string statements)
    {
        var code = """
            namespace N
            {
                using System.Collections.Concurrent;
                using System.Collections.Generic;
                using System.IO;
                using System.Threading.Channels;
                using System.Threading.Tasks;

                public static class C
                {
                    public static async Task M(PARAMETER, string path)
                    {
                        await Task.Yield();
                        STATEMENTS
                    }

                    public static List<Channel<int>> Channels { get; } = [];

                    public static ConcurrentBag<Stream> Bag { get; } = [];
                }
            }
            """.AssertReplace("PARAMETER", parameter)
               .AssertReplace("STATEMENTS", statements);

        RoslynAssert.Diagnostics(new LocalDeclarationAnalyzer(), ExpectedDiagnostic.Create(Descriptors.IDISP001DisposeCreated), code);
    }
}
