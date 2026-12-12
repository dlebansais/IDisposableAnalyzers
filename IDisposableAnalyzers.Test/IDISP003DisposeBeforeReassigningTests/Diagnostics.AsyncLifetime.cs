namespace IDisposableAnalyzers.Test.IDISP003DisposeBeforeReassigningTests;

using System.Linq;
using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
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
                FIELD

                INITIALIZE

                DISPOSE

                [Fact]
                public void Test() { TEST }
            }
        }
        """;

    // The member is not disposed before the assignment, or a test assigns it.
    [TestCase("private Disposable? disposable;", "public Task InitializeAsync() { ↓this.disposable = new Disposable(); return Task.CompletedTask; }", "public Task DisposeAsync() => Task.CompletedTask;", "")]
    [TestCase("private Disposable? disposable;", "public Task InitializeAsync() { this.disposable = new Disposable(); ↓this.disposable = new Disposable(); return Task.CompletedTask; }", "public Task DisposeAsync() { this.disposable?.Dispose(); return Task.CompletedTask; }", "")]
    [TestCase("private Disposable? disposable = new();", "public Task InitializeAsync() { ↓this.disposable = new Disposable(); return Task.CompletedTask; }", "public Task DisposeAsync() { this.disposable?.Dispose(); return Task.CompletedTask; }", "")]
    [TestCase("private Disposable? disposable;", "public Task InitializeAsync() => Task.CompletedTask;", "public Task DisposeAsync() { this.disposable?.Dispose(); return Task.CompletedTask; }", "↓this.disposable = new Disposable();")]
    public static void NotDisposedBeforeInIAsyncLifetime(string field, string initialize, string dispose, string test)
    {
        var code = AsyncLifetimeCode.AssertReplace("FIELD", field)
                                    .AssertReplace("INITIALIZE", initialize)
                                    .AssertReplace("DISPOSE", dispose)
                                    .AssertReplace("TEST", test);

        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code, settings: Settings.Default.WithMetadataReferences(x => x.Append(XunitStandIn.Version2)));
    }

    // NUnit calls SetUp for each test of the same instance.
    [Test]
    public static void AssignedInSetUpAndDisposedInDispose()
    {
        var code = """
            namespace N
            {
                using System;
                using System.IO;
                using NUnit.Framework;

                public sealed class Tests : IDisposable
                {
                    private Stream? stream;

                    [SetUp]
                    public void SetUp() => ↓this.stream = File.OpenRead("x");

                    public void Dispose() => this.stream?.Dispose();
                }
            }
            """;

        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
    }
}
