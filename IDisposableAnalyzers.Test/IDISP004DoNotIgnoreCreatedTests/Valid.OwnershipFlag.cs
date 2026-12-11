namespace IDisposableAnalyzers.Test.IDISP004DoNotIgnoreCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid
{
    [TestCase("new System.Net.Sockets.NetworkStream(new System.Net.Sockets.Socket(System.Net.Sockets.SocketType.Stream, System.Net.Sockets.ProtocolType.Tcp), ownsSocket: true)")]
    [TestCase("System.Xml.XmlDictionaryWriter.CreateTextWriter(System.IO.File.OpenRead(string.Empty))")]
    [TestCase("new System.IO.StreamReader(System.IO.File.OpenRead(string.Empty), System.Text.Encoding.UTF8, true, 1024, LeaveOpenFalse)")]
    [TestCase("System.Text.Encoding.CreateTranscodingStream(System.IO.File.OpenRead(string.Empty), System.Text.Encoding.UTF8, System.Text.Encoding.Unicode)")]
    public static void InlineOwnedThroughOwnershipFlag(string expression)
    {
        var code = """
            namespace N
            {
                using System;

                public static class C
                {
                    private const bool LeaveOpenFalse = false;

                    public static void M()
                    {
                        using var wrapper = EXPRESSION;
                        GC.KeepAlive(wrapper);
                    }
                }
            }
            """.AssertReplace("EXPRESSION", expression);

        RoslynAssert.Valid(Analyzer, code);
    }
}
