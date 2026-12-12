namespace IDisposableAnalyzers.Test.IDISP006ImplementIDisposableTests;

using System.Linq;
using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    internal static class AsyncLifetime
    {
        private const string AsyncLifetimeCode = """
            namespace N
            {
                using System;
                using System.Threading.Tasks;
                using Xunit;

                public sealed class Disposable : IDisposable
                {
                    public void Dispose()
                    {
                    }
                }

                public class Tests : IAsyncLifetime
                {
                    ↓FIELD

                    INITIALIZE

                    DISPOSE

                    [Fact]
                    public void Test() { TEST }
                }
            }
            """;

        private static readonly FieldAndPropertyDeclarationAnalyzer Analyzer = new();
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP006ImplementIDisposable);

        [TestCase("private Disposable? disposable;", "public Task InitializeAsync() { this.disposable = new Disposable(); return Task.CompletedTask; }", "public Task DisposeAsync() => Task.CompletedTask;", "")]
        [TestCase("private Disposable? disposable;", "public Task InitializeAsync() { this.disposable = new Disposable(); return Task.CompletedTask; }", "public Task DisposeAsync() => Task.CompletedTask; public Task DisposeAsync(int n) { this.disposable?.Dispose(); return Task.CompletedTask; }", "")]
        [TestCase("private readonly Disposable disposable = new();", "public Task InitializeAsync() => Task.CompletedTask;", "public Task DisposeAsync() => Task.CompletedTask;", "")]
        public static void NotDisposedInDisposeAsyncOfIAsyncLifetime(string field, string initialize, string dispose, string test)
        {
            var code = AsyncLifetimeCode.AssertReplace("FIELD", field)
                                        .AssertReplace("INITIALIZE", initialize)
                                        .AssertReplace("DISPOSE", dispose)
                                        .AssertReplace("TEST", test);

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code, settings: Settings.Default.WithMetadataReferences(x => x.Append(XunitStandIn.Version2)));
        }
    }
}
