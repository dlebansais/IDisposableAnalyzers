namespace IDisposableAnalyzers.Test.IDISP003DisposeBeforeReassigningTests;

using System.Linq;
using Gu.Roslyn.Asserts;
using NUnit.Framework;

// ReSharper disable once UnusedTypeParameter
internal static partial class Valid<T>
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

    // xUnit creates an instance for each test, or for each fixture, and calls InitializeAsync and DisposeAsync once.
    [TestCase("private Disposable? disposable;", "public Task InitializeAsync() { this.disposable = new Disposable(); return Task.CompletedTask; }", "public Task DisposeAsync() { this.disposable?.Dispose(); return Task.CompletedTask; }")]
    [TestCase("private Disposable? disposable;", "public Task InitializeAsync() { this.disposable = new Disposable(); return Task.CompletedTask; }", "public Task DisposeAsync() { this.disposable?.Dispose(); this.disposable = null; return Task.CompletedTask; }")]
    [TestCase("private Disposable disposable = null!;", "public async Task InitializeAsync() { await Task.Yield(); this.disposable = new Disposable(); }", "public async Task DisposeAsync() { await Task.Yield(); this.disposable.Dispose(); }")]
    [TestCase("private Disposable? disposable;", "Task IAsyncLifetime.InitializeAsync() { this.disposable = new Disposable(); return Task.CompletedTask; }", "Task IAsyncLifetime.DisposeAsync() { this.disposable?.Dispose(); return Task.CompletedTask; }")]
    [TestCase("private Disposable? disposable;", "public virtual Task InitializeAsync() { this.Create(); return Task.CompletedTask; } private void Create() => this.disposable = new Disposable();", "public virtual Task DisposeAsync() { this.disposable?.Dispose(); return Task.CompletedTask; }")]
    [TestCase("private readonly Disposable disposable = new();", "public Task InitializeAsync() => Task.CompletedTask;", "public Task DisposeAsync() { this.disposable.Dispose(); return Task.CompletedTask; }")]
    [TestCase("private readonly Disposable disposable; public Tests() { this.disposable = new Disposable(); }", "public Task InitializeAsync() => Task.CompletedTask;", "public Task DisposeAsync() { this.disposable.Dispose(); return Task.CompletedTask; }")]
    public static void DisposedInDisposeAsyncOfIAsyncLifetime(string field, string initialize, string dispose)
    {
        var code = AsyncLifetimeCode.AssertReplace("FIELD", field)
                                    .AssertReplace("INITIALIZE", initialize)
                                    .AssertReplace("DISPOSE", dispose)
                                    .AssertReplace("TEST", "Console.WriteLine(this.disposable);");

        RoslynAssert.Valid(Analyzer, code, settings: Settings.Default.WithMetadataReferences(x => x.Append(XunitStandIn.Version2)));
        RoslynAssert.Valid(
            Analyzer,
            code.Replace(" Task InitializeAsync", " ValueTask InitializeAsync", System.StringComparison.Ordinal)
                .Replace(" Task DisposeAsync", " ValueTask DisposeAsync", System.StringComparison.Ordinal)
                .Replace("Task IAsyncLifetime.InitializeAsync", "ValueTask IAsyncLifetime.InitializeAsync", System.StringComparison.Ordinal)
                .Replace("Task IAsyncLifetime.DisposeAsync", "ValueTask IAsyncDisposable.DisposeAsync", System.StringComparison.Ordinal)
                .Replace("Task.CompletedTask", "default", System.StringComparison.Ordinal),
            settings: Settings.Default.WithMetadataReferences(x => x.Append(XunitStandIn.Version3)));
    }

    [Test]
    public static void DisposedInOverrideOfDisposeAsyncOfIAsyncLifetime()
    {
        var code = """
            namespace N
            {
                using System.Threading.Tasks;
                using Xunit;

                public abstract class TestBase : IAsyncLifetime
                {
                    public virtual Task InitializeAsync() => Task.CompletedTask;

                    public virtual Task DisposeAsync() => Task.CompletedTask;
                }

                public class Tests : TestBase
                {
                    private readonly Disposable disposable1 = new();
                    private Disposable? disposable2;

                    public override async Task InitializeAsync()
                    {
                        await base.InitializeAsync();
                        this.disposable2 = new Disposable();
                    }

                    public override async Task DisposeAsync()
                    {
                        this.disposable1.Dispose();
                        this.disposable2?.Dispose();
                        await base.DisposeAsync();
                    }
                }
            }
            """;

        RoslynAssert.Valid(Analyzer, new[] { DisposableCode, code }, settings: Settings.Default.WithMetadataReferences(x => x.Append(XunitStandIn.Version2)));
    }

    // MSTest creates an instance for each test, and disposes it after the test. NUnit disposes a fixture after OneTimeTearDown.
    [TestCase("Microsoft.VisualStudio.TestTools.UnitTesting", "TestInitialize", "IDisposable", "public void Dispose() => this.disposable?.Dispose();")]
    [TestCase("Microsoft.VisualStudio.TestTools.UnitTesting", "TestInitialize", "IDisposable", "public void Dispose() { this.disposable?.Dispose(); this.disposable = null; }")]
    [TestCase("Microsoft.VisualStudio.TestTools.UnitTesting", "TestInitialize", "IAsyncDisposable", "public System.Threading.Tasks.ValueTask DisposeAsync() { this.disposable?.Dispose(); return default; }")]
    [TestCase("NUnit.Framework", "OneTimeSetUp", "IDisposable", "public void Dispose() => this.disposable?.Dispose();")]
    [TestCase("NUnit.Framework", "OneTimeSetUp", "IDisposable", "public void Dispose() { this.disposable?.Dispose(); this.disposable = null; }")]
    [TestCase("NUnit.Framework", "OneTimeSetUp", "IAsyncDisposable", "public System.Threading.Tasks.ValueTask DisposeAsync() { this.disposable?.Dispose(); return default; }")]
    public static void InitializedOnceAndDisposedInDispose(string framework, string attribute, string type, string dispose)
    {
        var code = """
            namespace N
            {
                using System;
                using FRAMEWORK;

                public sealed class Tests : TYPE
                {
                    private Disposable? disposable;

                    [ATTRIBUTE]
                    public void Initialize() => this.disposable = new Disposable();

                    DISPOSE
                }
            }
            """.AssertReplace("FRAMEWORK", framework)
               .AssertReplace("ATTRIBUTE", attribute)
               .AssertReplace("TYPE", type)
               .AssertReplace("DISPOSE", dispose);

        RoslynAssert.Valid(Analyzer, DisposableCode, code);
    }
}
