namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid<T>
{
    [Test]
    public static void ImplicitConversionReturnsCached()
    {
        var code = """
            namespace N;

            using System;

            public sealed class Handle : IDisposable
            {
                private static readonly Handle Default = new();

                public static implicit operator Handle(int value) => Default;

                public void Dispose()
                {
                }
            }

            public static class C
            {
                public static void M()
                {
                    Handle h = 5;
                }
            }
            """;

        RoslynAssert.Valid(Analyzer, code);
    }
}
