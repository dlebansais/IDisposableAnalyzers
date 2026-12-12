namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using System.Linq;
using Gu.Roslyn.Asserts;
using Microsoft.CodeAnalysis.Diagnostics;
using NUnit.Framework;

// ReSharper disable once UnusedTypeParameter
internal static partial class Valid<T>
{
    private static readonly DiagnosticAnalyzer[] AnalyzersOfHttpClientFactory =
    [
        new T(),
        new CreationAnalyzer(),
        new DisposeCallAnalyzer(),
        new FieldAndPropertyDeclarationAnalyzer(),
        new ReturnValueAnalyzer(),
        new UsingStatementAnalyzer(),
    ];

    // The factory owns the handler, and the documentation of .NET does not dispose the clients.
    [TestCase("""var client = factory.CreateClient("a"); return await client.GetStringAsync(uri);""")]
    [TestCase("var client = factory.CreateClient(); return await client.GetStringAsync(uri);")]
    [TestCase("""using var client = factory.CreateClient("a"); return await client.GetStringAsync(uri);""")]
    [TestCase("using (var client = factory.CreateClient()) { return await client.GetStringAsync(uri); }")]
    [TestCase("""return await factory.CreateClient("a").GetStringAsync(uri);""")]
    [TestCase("return await factory.CreateClient().GetStringAsync(uri);")]
    public static void HttpClientFactory(string statements)
    {
        var code = """
            namespace N
            {
                using System;
                using System.Net.Http;
                using System.Threading.Tasks;

                public static class C
                {
                    public static async Task<string> M(IHttpClientFactory factory, Uri uri)
                    {
                        STATEMENTS
                    }
                }
            }
            """.AssertReplace("STATEMENTS", statements);
        ValidWithHttpClientFactory(code);
    }

    [TestCase("""this.client = factory.CreateClient("a");""")]
    [TestCase("this.client = factory.CreateClient();")]
    public static void FieldFromHttpClientFactory(string statement)
    {
        var code = """
            namespace N
            {
                using System;
                using System.Net.Http;
                using System.Threading.Tasks;

                public class C
                {
                    private readonly HttpClient client;

                    public C(IHttpClientFactory factory)
                    {
                        STATEMENT
                    }

                    public Task<string> M(Uri uri) => this.client.GetStringAsync(uri);
                }
            }
            """.AssertReplace("STATEMENT", statement);
        ValidWithHttpClientFactory(code);
    }

    [Test]
    public static void DisposedFieldFromHttpClientFactory()
    {
        var code = """
            namespace N
            {
                using System;
                using System.Net.Http;

                public sealed class C : IDisposable
                {
                    private readonly HttpClient client;

                    public C(IHttpClientFactory factory)
                    {
                        this.client = factory.CreateClient();
                    }

                    public void Dispose() => this.client.Dispose();
                }
            }
            """;
        ValidWithHttpClientFactory(code);
    }

    private static void ValidWithHttpClientFactory(string code)
    {
        var settings = Settings.Default.WithMetadataReferences(x => x.Append(HttpClientFactoryStandIn.Reference));
        foreach (var analyzer in AnalyzersOfHttpClientFactory)
        {
            RoslynAssert.Valid(analyzer, code, settings: settings);
        }
    }
}
