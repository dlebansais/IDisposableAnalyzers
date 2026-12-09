namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid<T>
{
    [TestCase("using var cts = new CancellationTokenSource();")]
    [TestCase("using CancellationTokenSource cts = new();")]
    public static void RegistrationOnLocalSourceDisposedByUsingDeclaration(string declaration)
    {
        var code = """
            namespace N;

            using System.Threading;

            public static class C
            {
                public static void M()
                {
                    using var cts = new CancellationTokenSource();
                    var r = cts.Token.Register(() => { });
                }
            }
            """.AssertReplace("using var cts = new CancellationTokenSource();", declaration);

        RoslynAssert.Valid(Analyzer, Descriptor, code);
    }

    [Test]
    public static void RegistrationOnLocalSourceDisposedByUsingStatement()
    {
        var code = """
            namespace N;

            using System.Threading;

            public static class C
            {
                public static void M()
                {
                    using (var cts = new CancellationTokenSource())
                    {
                        var r = cts.Token.Register(() => { });
                    }
                }
            }
            """;

        RoslynAssert.Valid(Analyzer, Descriptor, code);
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
                    var r = cts.Token.Register(() => { });
                    cts.Dispose();
                }
            }
            """;

        RoslynAssert.Valid(Analyzer, Descriptor, code);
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
                    var r = CancellationToken.None.Register(() => { });
                }
            }
            """.AssertReplace("CancellationToken.None", token);

        RoslynAssert.Valid(Analyzer, Descriptor, code);
    }

    [Test]
    public static void RegistrationOnParameterUsingDeclaration()
    {
        var code = """
            namespace N;

            using System.Threading;
            using System.Threading.Tasks;

            public static class C
            {
                public static async Task M(CancellationToken token)
                {
                    using var r = token.Register(() => { });
                    await Task.Delay(1, token);
                }
            }
            """;

        RoslynAssert.Valid(Analyzer, Descriptor, code);
    }

    [Test]
    public static void RegistrationOnParameterAwaitUsingDeclaration()
    {
        var code = """
            namespace N;

            using System.Threading;
            using System.Threading.Tasks;

            public static class C
            {
                public static async Task M(CancellationToken token)
                {
                    await using var r = token.Register(() => { });
                    await Task.Delay(1, token);
                }
            }
            """;

        RoslynAssert.Valid(Analyzer, Descriptor, code);
    }

    [Test]
    public static void RegistrationOnParameterUsingStatement()
    {
        var code = """
            namespace N;

            using System.Threading;
            using System.Threading.Tasks;

            public static class C
            {
                public static async Task M(CancellationToken token)
                {
                    using (token.Register(() => { }))
                    {
                        await Task.Delay(1, token);
                    }
                }
            }
            """;

        RoslynAssert.Valid(Analyzer, Descriptor, code);
    }
}
