namespace IDisposableAnalyzers.Test.IDISP006ImplementIDisposableTests;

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
                using System;

                public class C
                {
                    ↓private readonly IDisposable disposable;

                    public C(IFactory factory)
                    {
                        this.disposable = factory.Create();
                    }
                }
            }
            """;
        RoslynAssert.Diagnostics(new FieldAndPropertyDeclarationAnalyzer(), ExpectedDiagnostic.Create(Descriptors.IDISP006ImplementIDisposable), factory, code);
    }

    [Test]
    public static void CreatedByWrappedInterface()
    {
        var factory = """
            namespace N
            {
                using System;

                public interface IFactory
                {
                    IDisposable Create();
                }

                public static class Extensions
                {
                    public static IDisposable Start(this IFactory factory) => factory.Create();
                }
            }
            """;

        var code = """
            namespace N
            {
                using System;

                public class C
                {
                    ↓private readonly IDisposable disposable;

                    public C(IFactory factory)
                    {
                        this.disposable = factory.Start();
                    }
                }
            }
            """;
        RoslynAssert.Diagnostics(new FieldAndPropertyDeclarationAnalyzer(), ExpectedDiagnostic.Create(Descriptors.IDISP006ImplementIDisposable), factory, code);
    }
}
