namespace IDisposableAnalyzers.Test.IDISP004DoNotIgnoreCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    internal static class AuthenticatedStream
    {
        private static readonly CreationAnalyzer Analyzer = new();
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP004DoNotIgnoreCreated);

        [TestCase("new SslStream(↓new NetworkStream(socket), leaveInnerStreamOpen: true)")]
        [TestCase("new NegotiateStream(↓new NetworkStream(socket), leaveInnerStreamOpen: true)")]
        public static void InlineNotOwnedWhenLeaveInnerStreamOpen(string expression)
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
                            using var wrapper = new SslStream(↓new NetworkStream(socket), leaveInnerStreamOpen: true);
                            GC.KeepAlive(wrapper);
                        }
                    }
                }
                """.AssertReplace("new SslStream(↓new NetworkStream(socket), leaveInnerStreamOpen: true)", expression);

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }
    }
}
