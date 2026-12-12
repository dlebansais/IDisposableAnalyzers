namespace IDisposableAnalyzers.Test;

using Gu.Roslyn.Asserts;
using Microsoft.CodeAnalysis;

// The factory of Microsoft.Extensions.Http, without source the analyzers could read, like that of the real assembly.
internal static class HttpClientFactoryStandIn
{
    internal static readonly MetadataReference Reference = BinaryReference.Compile("""
        namespace System.Net.Http
        {
            public interface IHttpClientFactory
            {
                HttpClient CreateClient(string name);
            }

            public static class HttpClientFactoryExtensions
            {
                public static HttpClient CreateClient(this IHttpClientFactory factory) => factory.CreateClient(string.Empty);
            }
        }

        namespace Library
        {
            using System.Net.Http;

            public interface IOtherFactory
            {
                HttpClient CreateClient();
            }
        }
        """);
}
