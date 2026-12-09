namespace IDisposableAnalyzers.Test.IDISP004DoNotIgnoreCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    internal static class CancellationTokenRegister
    {
        private static readonly CreationAnalyzer Analyzer = new();
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP004DoNotIgnoreCreated);

        [TestCase("_ = ↓token.Register(() => { });")]
        [TestCase("↓token.Register(() => { });")]
        [TestCase("_ = ↓token.UnsafeRegister(_ => { }, null);")]
        public static void RegistrationOnParameter(string statement)
        {
            var code = """
                namespace N;

                using System.Threading;

                public static class C
                {
                    public static void M(CancellationToken token)
                    {
                        _ = ↓token.Register(() => { });
                    }
                }
                """.AssertReplace("_ = ↓token.Register(() => { });", statement);

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }

        [Test]
        public static void RegistrationOnParameterCapturingLocalSource()
        {
            var code = """
                namespace N;

                using System.Threading;
                using System.Threading.Tasks;

                public static class C
                {
                    public static async Task M(CancellationToken token)
                    {
                        using var cts = new CancellationTokenSource();
                        ↓token.Register(cts.Cancel);
                        await Task.Delay(1, cts.Token);
                    }
                }
                """;

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }

        [Test]
        public static void RegistrationOnFieldSource()
        {
            var code = """
                namespace N;

                using System;
                using System.Threading;

                public sealed class C : IDisposable
                {
                    private readonly CancellationTokenSource cts = new CancellationTokenSource();

                    public void Start(Action callback)
                    {
                        ↓this.cts.Token.Register(callback);
                    }

                    public void Dispose()
                    {
                        this.cts.Dispose();
                    }
                }
                """;

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }

        [Test]
        public static void RegistrationOnInjectedToken()
        {
            var code = """
                namespace N;

                using System;
                using System.Threading;

                public sealed class C
                {
                    private readonly CancellationToken token;

                    public C(CancellationToken token)
                    {
                        this.token = token;
                    }

                    public void Start(Action callback)
                    {
                        ↓this.token.Register(callback);
                    }
                }
                """;

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }

        [Test]
        public static void RegistrationOnStaticToken()
        {
            var code = """
                namespace N;

                using System;
                using System.Threading;

                public static class C
                {
                    private static readonly CancellationTokenSource Shutdown = new CancellationTokenSource();

                    public static void OnShutdown(Action callback)
                    {
                        ↓Shutdown.Token.Register(callback);
                    }
                }
                """;

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }

        [Test]
        public static void RegistrationOnReturnedLocalSource()
        {
            var code = """
                namespace N;

                using System.Threading;

                public static class C
                {
                    public static CancellationTokenSource M()
                    {
                        var cts = new CancellationTokenSource();
                        _ = ↓cts.Token.Register(() => { });
                        return cts;
                    }
                }
                """;

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }

        [Test]
        public static void RegistrationOnLocalSourceStoredInField()
        {
            var code = """
                namespace N;

                using System.Threading;

                public sealed class C
                {
                    private CancellationTokenSource? last;

                    public void M()
                    {
                        var cts = new CancellationTokenSource();
                        this.last = cts;
                        _ = ↓cts.Token.Register(() => { });
                        cts.Dispose();
                    }
                }
                """;

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }

        [Test]
        public static void RegistrationOnLocalCopyOfParameter()
        {
            var code = """
                namespace N;

                using System.Threading;

                public static class C
                {
                    public static void M(CancellationToken parameter)
                    {
                        var token = parameter;
                        _ = ↓token.Register(() => { });
                    }
                }
                """;

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }

        [Test]
        public static void RegistrationOnReassignedLocalCopy()
        {
            var code = """
                namespace N;

                using System.Threading;

                public static class C
                {
                    public static void M(CancellationToken parameter)
                    {
                        using var cts = new CancellationTokenSource();
                        var token = cts.Token;
                        token = parameter;
                        _ = ↓token.Register(() => { });
                    }
                }
                """;

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }
    }
}
