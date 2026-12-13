namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

// ReSharper disable once UnusedTypeParameter
internal static partial class Valid<T>
{
    // The code that reads the channel, the task, the queue or the pair gets the value and disposes it.
    [TestCase("Channel<Stream> x", "var s = File.OpenRead(path); await x.Writer.WriteAsync(s);")]
    [TestCase("Channel<Stream> x", "var s = File.OpenRead(path); x.Writer.TryWrite(s);")]
    [TestCase("Channel<Stream> x", "var s = File.OpenRead(path); if (!x.Writer.TryWrite(s)) { s.Dispose(); }")]
    [TestCase("ChannelWriter<Stream> x", "var s = File.OpenRead(path); await x.WriteAsync(s).ConfigureAwait(false);")]
    [TestCase("ChannelWriter<StreamReader> x", "var s = File.OpenRead(path); await x.WriteAsync(new StreamReader(s));")]
    [TestCase("TaskCompletionSource<Stream> x", "var s = File.OpenRead(path); x.SetResult(s);")]
    [TestCase("TaskCompletionSource<Stream> x", "var s = File.OpenRead(path); x.TrySetResult(s);")]
    [TestCase("TaskCompletionSource<Stream> x", "var s = File.OpenRead(path); if (!x.TrySetResult(s)) { s.Dispose(); }")]
    [TestCase("PriorityQueue<Stream, int> x", "var s = File.OpenRead(path); x.Enqueue(s, 1);")]
    [TestCase("LinkedList<Stream> x", "var s = File.OpenRead(path); x.AddFirst(s);")]
    [TestCase("LinkedList<Stream> x", "var s = File.OpenRead(path); x.AddLast(s);")]
    [TestCase("LinkedList<Stream> x", "var s = File.OpenRead(path); x.AddBefore(x.First!, s);")]
    [TestCase("LinkedList<Stream> x", "var s = File.OpenRead(path); x.AddAfter(x.First!, s);")]
    [TestCase("List<Stream> x", "var s = File.OpenRead(path); x.AddRange([s]);")]
    [TestCase("List<Stream> x", "var s = File.OpenRead(path); x.AddRange(new[] { s });")]
    [TestCase("List<Stream> x", "var s = File.OpenRead(path); Stream[] array = [s]; x.AddRange(array);")]
    [TestCase("List<KeyValuePair<int, Stream>> x", "var s = File.OpenRead(path); x.Add(new KeyValuePair<int, Stream>(1, s));")]
    [TestCase("List<KeyValuePair<int, Stream>> x", "var s = File.OpenRead(path); x.Add(new(1, s));")]
    [TestCase("List<KeyValuePair<int, FileStream>> x", "var s = File.OpenRead(path); x.Add(KeyValuePair.Create(1, s));")]
    public static void GivenToConsumer(string parameter, string statements)
    {
        var code = """
            namespace N
            {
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
                }
            }
            """.AssertReplace("PARAMETER", parameter)
               .AssertReplace("STATEMENTS", statements);

        RoslynAssert.Valid(Analyzer, Descriptor, code);
    }
}
