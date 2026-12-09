namespace IDisposableAnalyzers.Test.IDISP004DoNotIgnoreCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid
{
    [TestCase("_ = cts.Token.Register(() => { });")]
    [TestCase("cts.Token.Register(() => { });")]
    [TestCase("_ = cts.Token.Register(() => { }, useSynchronizationContext: false);")]
    [TestCase("_ = cts.Token.UnsafeRegister(_ => { }, null);")]
    [TestCase("cts.Token.UnsafeRegister(_ => { }, null);")]
    public static void RegistrationOnLocalSourceDisposedByUsingDeclaration(string statement)
    {
        var code = """
            namespace N;

            using System.Threading;

            public static class C
            {
                public static void M()
                {
                    using var cts = new CancellationTokenSource();
                    _ = cts.Token.Register(() => { });
                }
            }
            """.AssertReplace("_ = cts.Token.Register(() => { });", statement);

        RoslynAssert.Valid(Analyzer, code);
    }

    [Test]
    public static void RegistrationOnLocalSourceDisposedByUsingStatement()
    {
        var code = """
            namespace N;

            using System.Threading;
            using System.Threading.Tasks;

            public static class C
            {
                public static async Task M()
                {
                    using (var cts = new CancellationTokenSource())
                    {
                        cts.Token.Register(() => { });
                        await Task.Delay(1, cts.Token);
                    }
                }
            }
            """;

        RoslynAssert.Valid(Analyzer, code);
    }

    [Test]
    public static void RegistrationOnLocalSourceDisposedExplicitly()
    {
        var code = """
            namespace N;

            using System.Threading;

            public static class C
            {
                public static void M()
                {
                    var cts = new CancellationTokenSource();
                    _ = cts.Token.Register(() => { });
                    cts.Dispose();
                }
            }
            """;

        RoslynAssert.Valid(Analyzer, code);
    }

    [TestCase("CancellationToken.None")]
    [TestCase("default(CancellationToken)")]
    public static void RegistrationOnTokenThatNeverCancels(string token)
    {
        var code = """
            namespace N;

            using System.Threading;

            public static class C
            {
                public static void M()
                {
                    _ = CancellationToken.None.Register(() => { });
                }
            }
            """.AssertReplace("CancellationToken.None", token);

        RoslynAssert.Valid(Analyzer, code);
    }

    [TestCase("var token = cts.Token;", "_ = token.Register(() => { });")]
    [TestCase("var token = cts.Token;", "_ = token.UnsafeRegister(_ => { }, null);")]
    [TestCase("CancellationToken token = cts.Token;", "token.Register(() => { });")]
    [TestCase("var token = CancellationToken.None;", "_ = token.Register(() => { });")]
    public static void RegistrationOnTokenCopiedToLocal(string declaration, string statement)
    {
        var code = """
            namespace N;

            using System.Threading;

            public static class C
            {
                public static void M()
                {
                    using var cts = new CancellationTokenSource();
                    var token = cts.Token;
                    _ = token.Register(() => { });
                }
            }
            """.AssertReplace("var token = cts.Token;", declaration)
               .AssertReplace("_ = token.Register(() => { });", statement);

        RoslynAssert.Valid(Analyzer, code);
    }
}
