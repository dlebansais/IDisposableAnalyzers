namespace IDisposableAnalyzers.Test.IDISP004DoNotIgnoreCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    internal static class OwnershipFlag
    {
        private static readonly CreationAnalyzer Analyzer = new();
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP004DoNotIgnoreCreated);

        [TestCase("new System.Net.Sockets.NetworkStream(↓new System.Net.Sockets.Socket(System.Net.Sockets.SocketType.Stream, System.Net.Sockets.ProtocolType.Tcp))")]
        [TestCase("System.Xml.XmlDictionaryWriter.CreateTextWriter(↓System.IO.File.OpenRead(string.Empty), System.Text.Encoding.UTF8, ownsStream: false)")]
        [TestCase("System.Text.Encoding.CreateTranscodingStream(↓System.IO.File.OpenRead(string.Empty), System.Text.Encoding.UTF8, System.Text.Encoding.Unicode, leaveOpen: true)")]
        [TestCase("new System.Security.Cryptography.CryptoStream(System.IO.Stream.Null, ↓System.Security.Cryptography.SHA256.Create(), System.Security.Cryptography.CryptoStreamMode.Write)")]
        [TestCase("new System.Security.Cryptography.CryptoStream(System.IO.Stream.Null, ↓new System.Security.Cryptography.FromBase64Transform(), System.Security.Cryptography.CryptoStreamMode.Write, leaveOpen: false)")]
        public static void InlineNotOwned(string expression)
        {
            var code = """
                namespace N
                {
                    using System;

                    public static class C
                    {
                        public static void M()
                        {
                            using var wrapper = EXPRESSION;
                            GC.KeepAlive(wrapper);
                        }
                    }
                }
                """.AssertReplace("EXPRESSION", expression);

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }

        [TestCase("resources.AddResource(\"a\", ↓System.IO.File.OpenRead(string.Empty), closeAfterWrite: false)")]
        [TestCase("resources.AddResource(\"a\", ↓System.IO.File.OpenRead(string.Empty))")]
        [TestCase("resources.AddResource(\"a\", ↓System.IO.File.OpenRead(string.Empty), flag)")]
        [TestCase("((System.Xml.IXmlTextWriterInitializer)writer).SetOutput(↓System.IO.File.OpenRead(string.Empty), System.Text.Encoding.UTF8, ownsStream: false)")]
        public static void InlineNotAcquired(string statement)
        {
            var code = """
                namespace N
                {
                    public static class C
                    {
                        public static void M(bool flag)
                        {
                            using var writer = System.Xml.XmlDictionaryWriter.CreateTextWriter(System.IO.Stream.Null);
                            using var resources = new System.Resources.ResourceWriter(System.IO.Stream.Null);
                            STATEMENT;
                        }
                    }
                }
                """.AssertReplace("STATEMENT", statement);

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }
    }
}
