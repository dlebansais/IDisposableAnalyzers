// ReSharper disable InconsistentNaming
namespace IDisposableAnalyzers.Test.IDISP014UseSingleInstanceOfHttpClientTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static class Valid
{
    private static readonly CreationAnalyzer Analyzer = new();

    [Test]
    public static void StaticFieldAssignedInInitializer()
    {
        var code = @"
namespace N
{
    using System.Net.Http;

    public class C
    {
        public static readonly HttpClient Client = new HttpClient();
    }
}";
        RoslynAssert.Valid(Analyzer, code);
    }

    [Test]
    public static void StaticFieldAssignedInStaticCtor()
    {
        var code = @"
namespace N
{
    using System;
    using System.Net.Http;

    public class C
    {
        private static readonly HttpClient _client;

        static C()
        {
            _client = new HttpClient(new HttpClientHandler { UseDefaultCredentials = false }) { BaseAddress = new Uri(""http://server/"") };
        }
    }
}";
        RoslynAssert.Valid(Analyzer, code);
    }

    [Test]
    public static void StaticPropertyAssignedInInitializer()
    {
        var code = @"
namespace N
{
    using System;
    using System.Net.Http;

    public class C
    {
        static C()
        {
            Client = new HttpClient(new HttpClientHandler() { UseDefaultCredentials = false }) { BaseAddress = new Uri(""http://server/"") };
        }

        public static HttpClient Client { get; }
    }
}";
        RoslynAssert.Valid(Analyzer, code);
    }

    [Test]
    public static void StaticPropertyAssignedInStaticCtor()
    {
        var code = @"
namespace N
{
    using System.Net.Http;

    public class C
    {
        public static HttpClient Client { get; } = new HttpClient();
    }
}";
        RoslynAssert.Valid(Analyzer, code);
    }

    [Test]
    public static void StaticLazyFieldAssignedInInitializer()
    {
        var code = @"
namespace N
{
    using System;
    using System.Net.Http;

    public class C
    {
        private static readonly Lazy<HttpClient> Client = new Lazy<HttpClient>(() => new HttpClient());
    }
}";
        RoslynAssert.Valid(Analyzer, code);
    }

    [Test]
    public static void StaticLazyPropertyAssignedInInitializer()
    {
        var code = @"
namespace N
{
    using System;
    using System.Net.Http;

    public class C
    {
        public static Lazy<HttpClient> Client { get; } = new(() => new HttpClient());
    }
}";
        RoslynAssert.Valid(Analyzer, code);
    }

    [Test]
    public static void StaticLazyFieldWithBlockBodiedFactoryAssignedInInitializer()
    {
        var code = @"
namespace N
{
    using System;
    using System.Net.Http;

    public class C
    {
        private static readonly Lazy<HttpClient> Client = new Lazy<HttpClient>(() => { return new HttpClient(); });
    }
}";
        RoslynAssert.Valid(Analyzer, code);
    }

    [Test]
    public static void StaticLazyPropertyWithBlockBodiedFactoryAssignedInInitializer()
    {
        var code = @"
namespace N
{
    using System;
    using System.Net.Http;

    public class C
    {
        public static Lazy<HttpClient> Client { get; } = new(() =>
        {
            return new HttpClient();
        });
    }
}";
        RoslynAssert.Valid(Analyzer, code);
    }

    [Test]
    public static void CustomHttpClient()
    {
        var httpClientCode = @"
namespace N
{
    using System;

    public sealed class HttpClient : IDisposable
    {
        public void Dispose()
        {
        }
    }
}";
        var code = @"
namespace N
{
    public class C
    {
        public C()
        {
            using (var client = new HttpClient())
            {
            }
        }
    }
}";
        RoslynAssert.Valid(Analyzer, httpClientCode, code);
    }

    [Test]
    public static void StaticFieldAssignedInInitializerTargetTypedNew()
    {
        var code = @"
namespace N
{
    using System.Net.Http;

    public class C
    {
        public static readonly HttpClient Client = new();
    }
}";
        RoslynAssert.Valid(Analyzer, code);
    }
}
