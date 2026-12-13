namespace IDisposableAnalyzers.Test.IDISP004DoNotIgnoreCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    // The consumer gets something else than the value.
    [TestCase("ValueTask M(ChannelWriter<long> x, string path) => x.WriteAsync(↓File.OpenRead(path).Length);")]
    [TestCase("void M(TaskCompletionSource<int> x, string path) => x.SetResult(↓File.OpenRead(path).ReadByte());")]
    [TestCase("void M(List<Stream> x) => x.AddRange(↓new BlockingCollection<Stream>());")]
    [TestCase("int M(string path) => new KeyValuePair<int, Stream>(1, ↓File.OpenRead(path)).Key;")]
    [TestCase("int M(string path) => KeyValuePair.Create(1, ↓File.OpenRead(path)).Key;")]
    [TestCase("void M(string path) { var pair = new KeyValuePair<int, Stream>(1, ↓File.OpenRead(path)); }")]
    [TestCase("int M(string path) { var pair = new KeyValuePair<int, Stream>(1, ↓File.OpenRead(path)); return pair.Key; }")]
    [TestCase("int M(string path) { var pair = KeyValuePair.Create(1, ↓File.OpenRead(path)); return pair.Value.ReadByte(); }")]
    public static void NotGivenToConsumer(string member)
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
                    public static List<Channel<int>> Channels { get; } = [];

                    public static ConcurrentBag<Stream> Bag { get; } = [];

                    public static Task<Stream>? Task { get; set; }

                    public static MEMBER
                }
            }
            """.AssertReplace("MEMBER", member);

        RoslynAssert.Diagnostics(new CreationAnalyzer(), ExpectedDiagnostic.Create(Descriptors.IDISP004DoNotIgnoreCreated), code);
    }
}
