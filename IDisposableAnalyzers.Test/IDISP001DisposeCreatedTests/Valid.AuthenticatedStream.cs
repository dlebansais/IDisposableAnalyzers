namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid<T>
{
    [TestCase("new SslStream(stream)")]
    [TestCase("new SslStream(stream, leaveInnerStreamOpen: false)")]
    [TestCase("new SslStream(stream, false)")]
    [TestCase("new NegotiateStream(stream)")]
    [TestCase("new NegotiateStream(stream, leaveInnerStreamOpen: false)")]
    public static void LocalWrappedByAuthenticatedStream(string expression)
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
                        var stream = new NetworkStream(socket);
                        using var wrapper = new SslStream(stream);
                        GC.KeepAlive(wrapper);
                    }
                }
            }
            """.AssertReplace("new SslStream(stream)", expression);

        RoslynAssert.Valid(Analyzer, code);
    }
}
