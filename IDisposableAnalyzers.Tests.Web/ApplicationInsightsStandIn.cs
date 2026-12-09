namespace IDisposableAnalyzers.Tests.Web;

using System.Linq;
using Gu.Roslyn.Asserts;
using Microsoft.CodeAnalysis;

// Application Insights 3 removed ApplicationInsightsLoggerFactoryExtensions. This binary stand-in keeps an extension
// method that returns ILoggerFactory, without source the analyzers could read, like the method of the real assembly.
internal static class ApplicationInsightsStandIn
{
    internal static readonly MetadataReference Reference = BinaryReference.Compile(@"
namespace Microsoft.Extensions.Logging
{
    using System;

    public static class ApplicationInsightsLoggerFactoryExtensions
    {
        public static ILoggerFactory AddApplicationInsights(this ILoggerFactory factory, IServiceProvider serviceProvider, LogLevel minLevel = LogLevel.Warning) => factory;
    }
}");

    internal static Settings Settings => Gu.Roslyn.Asserts.Settings.Default.WithMetadataReferences(x => x.Append(Reference));
}
