namespace IDisposableAnalyzers.Test.IDISP004DoNotIgnoreCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid
{
    [TestCase("_ = cts.Token.Register(() => { });")]
    [TestCase("cts.Token.Register(() => { });")]
    [TestCase("_ = cts.Token.Register(() => { }, useSynchronizationContext: false);")]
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
}
