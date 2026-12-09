namespace IDisposableAnalyzers.Test.IDISP004DoNotIgnoreCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    internal static class AsyncDisposable
    {
        private static readonly CreationAnalyzer Analyzer = new();
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP004DoNotIgnoreCreated);

        private const string AsyncOnlyCode = """
            namespace N;

            using System;
            using System.Threading.Tasks;

            public sealed class AsyncOnly : IAsyncDisposable
            {
                public static AsyncOnly Create() => new AsyncOnly();

                public ValueTask DisposeAsync() => ValueTask.CompletedTask;
            }
            """;

        [TestCase("new AsyncOnly()")]
        [TestCase("AsyncOnly.Create()")]
        public static void Ignored(string expression)
        {
            var code = """
                namespace N;

                public static class C
                {
                    public static void M()
                    {
                        ↓new AsyncOnly();
                    }
                }
                """.AssertReplace("new AsyncOnly()", expression);

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, AsyncOnlyCode, code);
        }
    }
}
