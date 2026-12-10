namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    internal static class AuthenticatedStream
    {
        private static readonly LocalDeclarationAnalyzer Analyzer = new();
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP001DisposeCreated);

        [TestCase("new SslStream(stream, leaveInnerStreamOpen: true)")]
        [TestCase("new SslStream(stream, true)")]
        [TestCase("new NegotiateStream(stream, leaveInnerStreamOpen: true)")]
        public static void LocalNotOwnedWhenLeaveInnerStreamOpen(string expression)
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
                            ↓var stream = new NetworkStream(socket);
                            using var wrapper = new SslStream(stream, leaveInnerStreamOpen: true);
                            GC.KeepAlive(wrapper);
                        }
                    }
                }
                """.AssertReplace("new SslStream(stream, leaveInnerStreamOpen: true)", expression);

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }
    }
}
