namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    internal static class OwnershipFlag
    {
        private static readonly LocalDeclarationAnalyzer Analyzer = new();
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP001DisposeCreated);

        [TestCase("new System.Net.Sockets.Socket(System.Net.Sockets.SocketType.Stream, System.Net.Sockets.ProtocolType.Tcp)", "new System.Net.Sockets.NetworkStream(inner)")]
        [TestCase("new System.Net.Sockets.Socket(System.Net.Sockets.SocketType.Stream, System.Net.Sockets.ProtocolType.Tcp)", "new System.Net.Sockets.NetworkStream(inner, false)")]
        [TestCase("new System.Net.Sockets.Socket(System.Net.Sockets.SocketType.Stream, System.Net.Sockets.ProtocolType.Tcp)", "new System.Net.Sockets.NetworkStream(inner, System.IO.FileAccess.Read)")]
        [TestCase("new System.Net.WebSockets.ClientWebSocket()", "System.Net.WebSockets.WebSocketStream.Create(inner, System.Net.WebSockets.WebSocketMessageType.Binary)")]
        [TestCase("new System.Net.WebSockets.ClientWebSocket()", "System.Net.WebSockets.WebSocketStream.Create(inner, System.Net.WebSockets.WebSocketMessageType.Binary, ownsWebSocket: false)")]
        [TestCase("new System.Net.WebSockets.ClientWebSocket()", "System.Net.WebSockets.WebSocketStream.CreateReadableMessageStream(inner)")]
        [TestCase("System.IO.File.OpenRead(string.Empty)", "new System.Text.Json.Utf8JsonWriter(inner)")]
        [TestCase("System.IO.File.OpenRead(string.Empty)", "System.Xml.XmlReader.Create(inner)")]
        [TestCase("System.IO.File.OpenRead(string.Empty)", "System.Xml.XmlWriter.Create(inner)")]
        [TestCase("System.IO.File.OpenRead(string.Empty)", "new System.Formats.Tar.TarWriter(inner, System.Formats.Tar.TarEntryFormat.Pax, leaveOpen: true)")]
        [TestCase("new System.Net.Http.HttpClientHandler()", "new System.Net.Http.HttpMessageInvoker(inner, disposeHandler: false)")]
        [TestCase("new System.Net.WebSockets.ClientWebSocket()", "System.Net.WebSockets.WebSocketStream.CreateWritableMessageStream(inner, System.Net.WebSockets.WebSocketMessageType.Binary)")]
        [TestCase("System.IO.File.OpenRead(string.Empty)", "System.Xml.XmlDictionaryWriter.CreateTextWriter(inner, System.Text.Encoding.UTF8, ownsStream: false)")]
        [TestCase("System.IO.File.OpenRead(string.Empty)", "System.Runtime.Serialization.Json.JsonReaderWriterFactory.CreateJsonWriter(inner, System.Text.Encoding.UTF8, false)")]
        [TestCase("System.IO.File.OpenRead(string.Empty)", "System.Text.Encoding.CreateTranscodingStream(inner, System.Text.Encoding.UTF8, System.Text.Encoding.Unicode, leaveOpen: true)")]
        [TestCase("System.IO.File.OpenRead(string.Empty)", "System.IO.MemoryMappedFiles.MemoryMappedFile.CreateFromFile(inner, null, 0, System.IO.MemoryMappedFiles.MemoryMappedFileAccess.Read, System.IO.HandleInheritability.None, true)")]
        public static void LocalNotOwned(string creation, string expression)
        {
            var code = """
                namespace N
                {
                    using System;

                    public static class C
                    {
                        public static void M()
                        {
                            ↓var inner = CREATION;
                            using var wrapper = EXPRESSION;
                            GC.KeepAlive(wrapper);
                        }
                    }
                }
                """.AssertReplace("CREATION", creation).AssertReplace("EXPRESSION", expression);

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }

        [TestCase("LeaveOpenTrue")]
        [TestCase("!false")]
        [TestCase("flag")]
        [TestCase("ReadOnlyFalse")]
        public static void LocalNotOwnedThroughConstantOrUnknownFlag(string leaveOpen)
        {
            var code = """
                namespace N
                {
                    using System;

                    public static class C
                    {
                        private const bool LeaveOpenTrue = true;
                        public static readonly bool ReadOnlyFalse = false;

                        public static void M(bool flag)
                        {
                            ↓var inner = System.IO.File.OpenRead(string.Empty);
                            using var wrapper = new System.IO.StreamReader(inner, System.Text.Encoding.UTF8, true, 1024, LEAVEOPEN);
                            GC.KeepAlive(wrapper);
                        }
                    }
                }
                """.AssertReplace("LEAVEOPEN", leaveOpen);

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }

        [TestCase("System.Security.Cryptography.SHA256.Create()", "new System.Security.Cryptography.CryptoStream(System.IO.Stream.Null, inner, System.Security.Cryptography.CryptoStreamMode.Write)")]
        [TestCase("System.Security.Cryptography.SHA256.Create()", "new System.Security.Cryptography.CryptoStream(System.IO.Stream.Null, inner, System.Security.Cryptography.CryptoStreamMode.Write, leaveOpen: false)")]
        [TestCase("System.Security.Cryptography.SHA256.Create()", "new System.Security.Cryptography.CryptoStream(System.IO.Stream.Null, inner, System.Security.Cryptography.CryptoStreamMode.Write, leaveOpen: true)")]
        [TestCase("new System.Security.Cryptography.FromBase64Transform()", "new System.Security.Cryptography.CryptoStream(System.IO.Stream.Null, inner, System.Security.Cryptography.CryptoStreamMode.Write)")]
        public static void TransformNotOwnedByCryptoStream(string creation, string expression)
        {
            var code = """
                namespace N
                {
                    using System;

                    public static class C
                    {
                        public static void M()
                        {
                            ↓var inner = CREATION;
                            using var wrapper = EXPRESSION;
                            GC.KeepAlive(wrapper);
                        }
                    }
                }
                """.AssertReplace("CREATION", creation).AssertReplace("EXPRESSION", expression);

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }

        [TestCase("((System.Xml.IXmlTextWriterInitializer)writer).SetOutput(stream, System.Text.Encoding.UTF8, ownsStream: false)")]
        [TestCase("resources.AddResource(\"a\", stream, closeAfterWrite: false)")]
        [TestCase("resources.AddResource(\"a\", stream)")]
        public static void LocalNotAcquired(string statement)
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
                            ↓var stream = System.IO.File.OpenRead(string.Empty);
                            STATEMENT;
                        }
                    }
                }
                """.AssertReplace("STATEMENT", statement);

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }
    }
}
