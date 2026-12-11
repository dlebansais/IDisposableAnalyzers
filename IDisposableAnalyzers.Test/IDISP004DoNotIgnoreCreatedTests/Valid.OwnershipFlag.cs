namespace IDisposableAnalyzers.Test.IDISP004DoNotIgnoreCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid
{
    private const string Sink = """
        namespace N
        {
            using System.IO;
            using System.Threading.Tasks;

            public interface ISink
            {
                void Add(Stream stream, bool leaveOpen);

                int AddIfOwned(Stream stream, bool ownsStream);

                Task AddAsync(Stream stream, bool leaveOpen);

                Task<int> CountAsync(Stream stream, bool leaveOpen);
            }

            public static class SinkExt
            {
                public static void AddTo(this Stream stream, ISink sink, bool leaveOpen) => sink.Add(stream, leaveOpen);
            }
        }
        """;

    [TestCase("new System.Net.Sockets.NetworkStream(new System.Net.Sockets.Socket(System.Net.Sockets.SocketType.Stream, System.Net.Sockets.ProtocolType.Tcp), ownsSocket: true)")]
    [TestCase("System.Xml.XmlDictionaryWriter.CreateTextWriter(System.IO.File.OpenRead(string.Empty))")]
    [TestCase("new System.IO.StreamReader(System.IO.File.OpenRead(string.Empty), System.Text.Encoding.UTF8, true, 1024, LeaveOpenFalse)")]
    [TestCase("System.Text.Encoding.CreateTranscodingStream(System.IO.File.OpenRead(string.Empty), System.Text.Encoding.UTF8, System.Text.Encoding.Unicode)")]
    [TestCase("new System.Formats.Tar.TarWriter(System.IO.File.OpenRead(string.Empty))")]
    [TestCase("new System.Net.Http.HttpMessageInvoker(new System.Net.Http.HttpClientHandler())")]
    [TestCase("new System.Resources.ResourceWriter(System.IO.File.OpenRead(string.Empty))")]
    [TestCase("System.Xml.XmlDictionaryReader.CreateBinaryReader(System.IO.File.OpenRead(string.Empty), System.Xml.XmlDictionaryReaderQuotas.Max)")]
    [TestCase("new System.Security.Cryptography.CryptoStream(System.IO.File.OpenRead(string.Empty), transform, System.Security.Cryptography.CryptoStreamMode.Read)")]
    public static void InlineOwnedThroughOwnershipFlag(string expression)
    {
        var code = """
            namespace N
            {
                using System;

                public static class C
                {
                    private const bool LeaveOpenFalse = false;

                    public static void M(System.Security.Cryptography.ICryptoTransform transform)
                    {
                        using var wrapper = EXPRESSION;
                        GC.KeepAlive(wrapper);
                    }
                }
            }
            """.AssertReplace("EXPRESSION", expression);

        RoslynAssert.Valid(Analyzer, code);
    }

    [TestCase("resources.AddResource(\"a\", System.IO.File.OpenRead(string.Empty), closeAfterWrite: true)")]
    [TestCase("((System.Xml.IXmlTextWriterInitializer)writer).SetOutput(System.IO.File.OpenRead(string.Empty), System.Text.Encoding.UTF8, ownsStream: true)")]
    public static void InlineAcquiredThroughOwnershipFlag(string statement)
    {
        var code = """
            namespace N
            {
                public static class C
                {
                    public static void M()
                    {
                        using var writer = System.Xml.XmlDictionaryWriter.CreateTextWriter(System.IO.Stream.Null);
                        using var resources = new System.Resources.ResourceWriter(System.IO.Stream.Null);
                        STATEMENT;
                    }
                }
            }
            """.AssertReplace("STATEMENT", statement);

        RoslynAssert.Valid(Analyzer, code);
    }

    [TestCase("sink.Add(File.OpenRead(string.Empty), leaveOpen: false)")]
    [TestCase("sink.AddIfOwned(File.OpenRead(string.Empty), ownsStream: true)")]
    [TestCase("await sink.AddAsync(File.OpenRead(string.Empty), leaveOpen: false)")]
    [TestCase("await sink.CountAsync(File.OpenRead(string.Empty), leaveOpen: false)")]
    [TestCase("File.OpenRead(string.Empty).AddTo(sink, leaveOpen: false)")]
    [TestCase("File.OpenRead(string.Empty)?.AddTo(sink, leaveOpen: false)")]
    [TestCase("SinkExt.AddTo(File.OpenRead(string.Empty), sink, leaveOpen: false)")]
    public static void InlineAcquiredThroughOwnershipFlagOfSource(string statement)
    {
        var code = """
            namespace N
            {
                using System.IO;
                using System.Threading.Tasks;

                public static class C
                {
                    public static async Task M(ISink sink)
                    {
                        await Task.Yield();
                        STATEMENT;
                    }
                }
            }
            """.AssertReplace("STATEMENT", statement);

        RoslynAssert.Valid(Analyzer, Sink, code);
    }
}
