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
    }
}
