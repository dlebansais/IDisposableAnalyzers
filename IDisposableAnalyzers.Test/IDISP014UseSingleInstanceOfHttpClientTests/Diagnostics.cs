namespace IDisposableAnalyzers.Test.IDISP014UseSingleInstanceOfHttpClientTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static class Diagnostics
{
    private static readonly CreationAnalyzer Analyzer = new();
    private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP014UseSingleInstanceOfHttpClient);

    [Test]
    public static void Using()
    {
        var code = @"
namespace N
{
    using System.Net.Http;
    using System.Threading.Tasks;

    public class C
    {
        static async Task<HttpResponseMessage> M()
        {
            using(var client = ↓new HttpClient())
            {
                return await client.GetAsync(string.Empty);
            }
        }
    }
}";
        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
    }

    [Test]
    public static void UsingFullyQualified()
    {
        var code = @"
namespace N
{
    using System.Net.Http;
    using System.Threading.Tasks;

    public class C
    {
        static async Task<HttpResponseMessage> M()
        {
            using(var client = ↓new System.Net.Http.HttpClient())
            {
                return await client.GetAsync(string.Empty);
            }
        }
    }
}";
        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
    }

    [Test]
    public static void Field()
    {
        var code = @"
namespace N
{
    using System.Net.Http;

    public class C
    {
       private readonly HttpClient client = ↓new HttpClient();
    }
}";
        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
    }

    [Test]
    public static void Property()
    {
        var code = @"
namespace N
{
    using System.Net.Http;

    public class C
    {
       public HttpClient Client { get; } = ↓new HttpClient();
    }
}";
        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
    }

    [Test]
    public static void UsingDeclarationTargetTypedNew()
    {
        var code = @"
namespace N
{
    using System.Net.Http;
    using System.Threading.Tasks;

    public class C
    {
        static async Task<HttpResponseMessage> M()
        {
            using HttpClient client = ↓new();
            return await client.GetAsync(string.Empty);
        }
    }
}";
        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
    }

    [Test]
    public static void FieldTargetTypedNew()
    {
        var code = @"
namespace N
{
    using System.Net.Http;

    public class C
    {
       private readonly HttpClient client = ↓new();
    }
}";
        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
    }

    [TestCase("public static HttpClient Get => Shared = ↓new HttpClient();")]
    [TestCase("public static void M() { Shared = ↓new HttpClient(); }")]
    [TestCase("public static HttpClient Get => Shared ?? ↓new HttpClient();")]
    [TestCase("public static HttpClient Get => Other = Shared ?? ↓new HttpClient();")]
    [TestCase("public HttpClient M() => Instance ??= ↓new HttpClient();")]
    [TestCase("public HttpClient M() => Instance = Instance ?? ↓new HttpClient();")]
    [TestCase("public HttpClient M() => Instance ?? (Instance = ↓new HttpClient());")]
    [TestCase("public static HttpClient Get => Other ?? (Shared = ↓new HttpClient());")]
    public static void AssignedWithoutSingleInstance(string member)
    {
        var code = @"
namespace N
{
    using System.Net.Http;

    public class C
    {
        public static HttpClient? Shared;
        public static HttpClient? Other;
        public HttpClient? Instance;

        public static HttpClient Get => Shared = ↓new HttpClient();
    }
}".AssertReplace("public static HttpClient Get => Shared = ↓new HttpClient();", member);
        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
    }
}
