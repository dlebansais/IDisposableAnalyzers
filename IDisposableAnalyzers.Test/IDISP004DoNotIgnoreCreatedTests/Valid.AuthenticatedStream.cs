namespace IDisposableAnalyzers.Test.IDISP004DoNotIgnoreCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid
{
    [TestCase("new SslStream(new NetworkStream(socket))")]
    [TestCase("new SslStream(new NetworkStream(socket), leaveInnerStreamOpen: false)")]
    [TestCase("new NegotiateStream(new NetworkStream(socket))")]
    [TestCase("new NegotiateStream(new NetworkStream(socket), leaveInnerStreamOpen: false)")]
    public static void InlineStreamWrappedByAuthenticatedStream(string expression)
    {
        var code = """
            namespace N
            {
                using System;
                using System.Net.Security;
                using System.Net.Sockets;

                public static class C
                {
                    public static void M(Socket socket)
                    {
                        using var wrapper = new SslStream(new NetworkStream(socket));
                        GC.KeepAlive(wrapper);
                    }
                }
            }
            """.AssertReplace("new SslStream(new NetworkStream(socket))", expression);

        RoslynAssert.Valid(Analyzer, code);
    }
}
