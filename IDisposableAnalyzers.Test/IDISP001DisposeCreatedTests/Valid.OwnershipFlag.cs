namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid<T>
{
    [TestCase("new System.Net.Sockets.Socket(System.Net.Sockets.SocketType.Stream, System.Net.Sockets.ProtocolType.Tcp)", "new System.Net.Sockets.NetworkStream(inner, true)")]
    [TestCase("new System.Net.Sockets.Socket(System.Net.Sockets.SocketType.Stream, System.Net.Sockets.ProtocolType.Tcp)", "new System.Net.Sockets.NetworkStream(inner, ownsSocket: true)")]
    [TestCase("new System.Net.Sockets.Socket(System.Net.Sockets.SocketType.Stream, System.Net.Sockets.ProtocolType.Tcp)", "new System.Net.Sockets.NetworkStream(inner, System.IO.FileAccess.Read, true)")]
    [TestCase("new System.Net.WebSockets.ClientWebSocket()", "System.Net.WebSockets.WebSocketStream.Create(inner, System.Net.WebSockets.WebSocketMessageType.Binary, ownsWebSocket: true)")]
    [TestCase("new System.Net.WebSockets.ClientWebSocket()", "System.Net.WebSockets.WebSocketStream.Create(inner, System.Net.WebSockets.WebSocketMessageType.Binary, TimeSpan.FromSeconds(1))")]
    [TestCase("System.IO.File.OpenRead(string.Empty)", "System.Xml.XmlDictionaryWriter.CreateTextWriter(inner)")]
    [TestCase("System.IO.File.OpenRead(string.Empty)", "System.Xml.XmlDictionaryWriter.CreateTextWriter(inner, System.Text.Encoding.UTF8)")]
    [TestCase("System.IO.File.OpenRead(string.Empty)", "System.Xml.XmlDictionaryWriter.CreateTextWriter(inner, System.Text.Encoding.UTF8, ownsStream: true)")]
    [TestCase("System.IO.File.OpenRead(string.Empty)", "System.Xml.XmlDictionaryWriter.CreateBinaryWriter(inner)")]
    [TestCase("System.IO.File.OpenRead(string.Empty)", "System.Runtime.Serialization.Json.JsonReaderWriterFactory.CreateJsonWriter(inner)")]
    [TestCase("System.IO.File.OpenRead(string.Empty)", "System.Runtime.Serialization.Json.JsonReaderWriterFactory.CreateJsonWriter(inner, System.Text.Encoding.UTF8, true)")]
    [TestCase("System.IO.File.OpenRead(string.Empty)", "System.Text.Encoding.CreateTranscodingStream(inner, System.Text.Encoding.UTF8, System.Text.Encoding.Unicode)")]
    [TestCase("System.IO.File.OpenRead(string.Empty)", "System.Text.Encoding.CreateTranscodingStream(inner, System.Text.Encoding.UTF8, System.Text.Encoding.Unicode, leaveOpen: false)")]
    [TestCase("System.IO.File.OpenRead(string.Empty)", "System.IO.MemoryMappedFiles.MemoryMappedFile.CreateFromFile(inner, null, 0, System.IO.MemoryMappedFiles.MemoryMappedFileAccess.Read, System.IO.HandleInheritability.None, false)")]
    public static void LocalOwnedThroughOwnershipFlag(string creation, string expression)
    {
        var code = """
            namespace N
            {
                using System;

                public static class C
                {
                    public static void M()
                    {
                        var inner = CREATION;
                        using var wrapper = EXPRESSION;
                        GC.KeepAlive(wrapper);
                    }
                }
            }
            """.AssertReplace("CREATION", creation).AssertReplace("EXPRESSION", expression);

        RoslynAssert.Valid(Analyzer, code);
    }

    [TestCase("System.IO.File.OpenRead(string.Empty)", "new System.IO.StreamReader(inner, System.Text.Encoding.UTF8, true, 1024, LeaveOpenFalse)")]
    [TestCase("System.IO.File.OpenRead(string.Empty)", "new System.IO.StreamReader(inner, System.Text.Encoding.UTF8, true, 1024, Flags.LeaveOpenFalse)")]
    [TestCase("System.IO.File.OpenRead(string.Empty)", "new System.IO.StreamReader(inner, System.Text.Encoding.UTF8, true, 1024, !true)")]
    [TestCase("System.IO.File.OpenRead(string.Empty)", "new System.IO.StreamReader(inner, System.Text.Encoding.UTF8, true, 1024, default)")]
    [TestCase("System.IO.File.OpenRead(string.Empty)", "new System.IO.StreamReader(inner, System.Text.Encoding.UTF8, true, 1024, default(bool))")]
    [TestCase("System.IO.File.OpenRead(string.Empty)", "new System.IO.StreamReader(inner, System.Text.Encoding.UTF8, true, 1024, (false))")]
    [TestCase("System.IO.File.OpenRead(string.Empty)", "System.Text.Encoding.CreateTranscodingStream(inner, System.Text.Encoding.UTF8, System.Text.Encoding.Unicode, LeaveOpenFalse)")]
    [TestCase("new System.Net.Sockets.Socket(System.Net.Sockets.SocketType.Stream, System.Net.Sockets.ProtocolType.Tcp)", "new System.Net.Sockets.NetworkStream(inner, OwnsTrue)")]
    public static void LocalOwnedThroughConstantOwnershipFlag(string creation, string expression)
    {
        var flags = """
            namespace N
            {
                public static class Flags
                {
                    public const bool LeaveOpenFalse = false;
                }
            }
            """;

        var code = """
            namespace N
            {
                using System;

                public static class C
                {
                    private const bool LeaveOpenFalse = false;
                    private const bool OwnsTrue = true;

                    public static void M()
                    {
                        var inner = CREATION;
                        using var wrapper = EXPRESSION;
                        GC.KeepAlive(wrapper);
                    }
                }
            }
            """.AssertReplace("CREATION", creation).AssertReplace("EXPRESSION", expression);

        RoslynAssert.Valid(Analyzer, flags, code);
    }

    [TestCase("((System.Xml.IXmlTextWriterInitializer)writer).SetOutput(stream, System.Text.Encoding.UTF8, ownsStream: true)")]
    [TestCase("resources.AddResource(\"a\", stream, closeAfterWrite: true)")]
    public static void LocalAcquiredThroughOwnershipFlag(string statement)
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
                        var stream = System.IO.File.OpenRead(string.Empty);
                        STATEMENT;
                    }
                }
            }
            """.AssertReplace("STATEMENT", statement);

        RoslynAssert.Valid(Analyzer, code);
    }
}
