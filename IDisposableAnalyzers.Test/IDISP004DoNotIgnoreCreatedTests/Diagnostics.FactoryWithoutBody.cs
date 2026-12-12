namespace IDisposableAnalyzers.Test.IDISP004DoNotIgnoreCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    // https://github.com/DotNetAnalyzers/IDisposableAnalyzers/issues/521
    [Test]
    public static void CreatedByInterface()
    {
        var factory = """
            namespace N
            {
                using System;

                public interface IFactory
                {
                    IDisposable Create();
                }
            }
            """;

        var code = """
            namespace N
            {
                public class C
                {
                    public string? M(IFactory factory) => ↓factory.Create().ToString();
                }
            }
            """;
        RoslynAssert.Diagnostics(new CreationAnalyzer(), ExpectedDiagnostic.Create(Descriptors.IDISP004DoNotIgnoreCreated), factory, code);
    }
}
