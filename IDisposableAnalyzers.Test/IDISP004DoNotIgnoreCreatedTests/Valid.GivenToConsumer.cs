namespace IDisposableAnalyzers.Test.IDISP004DoNotIgnoreCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid
{
    // The code that reads the channel, the task, the queue or the pair gets the value and disposes it.
    [TestCase("ValueTask M(ChannelWriter<Stream> x, string path) => x.WriteAsync(File.OpenRead(path));")]
    [TestCase("bool M(Channel<Stream> x, string path) => x.Writer.TryWrite(File.OpenRead(path));")]
    [TestCase("void M(TaskCompletionSource<Stream> x, string path) => x.SetResult(File.OpenRead(path));")]
    [TestCase("bool M(TaskCompletionSource<Stream> x, string path) => x.TrySetResult(File.OpenRead(path));")]
    [TestCase("void M(PriorityQueue<Stream, int> x, string path) => x.Enqueue(File.OpenRead(path), 1);")]
    [TestCase("void M(LinkedList<Stream> x, string path) => x.AddLast(File.OpenRead(path));")]
    [TestCase("void M(List<Stream> x, string path) => x.AddRange([File.OpenRead(path)]);")]
    [TestCase("void M(List<Stream> x, string path) => x.AddRange(new Stream[] { File.OpenRead(path) });")]
    [TestCase("KeyValuePair<int, Stream> M(string path) => new KeyValuePair<int, Stream>(1, File.OpenRead(path));")]
    [TestCase("KeyValuePair<int, Stream> M(string path) => new(1, File.OpenRead(path));")]
    [TestCase("KeyValuePair<int, FileStream> M(string path) => KeyValuePair.Create(1, File.OpenRead(path));")]
    [TestCase("void M(List<KeyValuePair<int, FileStream>> x, string path) => x.Add(KeyValuePair.Create(1, File.OpenRead(path)));")]
    [TestCase("KeyValuePair<int, Stream> M(string path) { var pair = new KeyValuePair<int, Stream>(1, File.OpenRead(path)); return pair; }")]
    [TestCase("void M(string path) { var pair = new KeyValuePair<int, Stream>(1, File.OpenRead(path)); pair.Value.Dispose(); }")]
    [TestCase("void M(string path) { var pair = new KeyValuePair<int, Stream?>(1, File.OpenRead(path)); pair.Value?.Dispose(); }")]
    [TestCase("void M(string path) { var pair = new KeyValuePair<int, Stream>(1, File.OpenRead(path)); using (pair.Value) { } }")]
    [TestCase("void M(string path) { var pair = new KeyValuePair<int, Stream>(1, File.OpenRead(path)); using var stream = pair.Value; }")]
    [TestCase("void M(List<KeyValuePair<int, FileStream>> x, string path) { var pair = KeyValuePair.Create(1, File.OpenRead(path)); x.Add(pair); }")]
    public static void GivenToConsumer(string member)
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
                    public static List<Channel<int>> Channels { get; } = [];

                    public static Task<Stream>? Task { get; set; }

                    public static MEMBER
                }
            }
            """.AssertReplace("MEMBER", member);

        RoslynAssert.Valid(Analyzer, code);
    }
}
