namespace IDisposableAnalyzers.Tests.Web.IDISP006ImplementIDisposableTests;

using Gu.Roslyn.Asserts;
using Microsoft.CodeAnalysis.Diagnostics;
using NUnit.Framework;

internal static class Valid
{
    private static readonly DiagnosticAnalyzer Analyzer = new FieldAndPropertyDeclarationAnalyzer();

    [Test]
    public static void FieldDisposeAsyncInDisposeAsync()
    {
        var code = @"
namespace N
{
    using System;
    using System.IO;
    using System.Threading.Tasks;

    public class C : IAsyncDisposable
    {
        private readonly IAsyncDisposable disposable = File.OpenRead(string.Empty);

        public async ValueTask DisposeAsync()
        {
            await this.disposable.DisposeAsync();
        }
    }
}";
        RoslynAssert.Valid(Analyzer, code);
    }

    [Test]
    public static void FieldDisposedInOverrideOfDisposeAsyncCoreOfCompiledBase()
    {
        var code = """
            namespace N;

            using System;
            using System.Threading.RateLimiting;
            using System.Threading.Tasks;

            public sealed class AsyncOnly : IAsyncDisposable
            {
                public ValueTask DisposeAsync() => ValueTask.CompletedTask;
            }

            public abstract class C : RateLimiter
            {
                private readonly AsyncOnly f = new AsyncOnly();

                protected override ValueTask DisposeAsyncCore() => this.f.DisposeAsync();
            }
            """;
        RoslynAssert.Valid(Analyzer, code);
    }

    [TestCase("FileStream? f;", "this.f = File.OpenRead(string.Empty);", "this.f?.Dispose();")]
    [TestCase("(FileStream A, FileStream B) f = (File.OpenRead(string.Empty), File.OpenRead(string.Empty));", "", "this.f.A.Dispose(); this.f.B.Dispose();")]
    [TestCase("FileStream f = File.OpenRead(string.Empty);", "", "this.f.Dispose();")]
    public static void FieldDisposedInStopAsyncOfTypeThatOverridesDisposeAsyncCore(string field, string start, string stop)
    {
        var code = """
            namespace N;

            using System;
            using System.IO;
            using System.Threading;
            using System.Threading.Tasks;
            using Microsoft.Extensions.Hosting;

            public class Base : IAsyncDisposable
            {
                public async ValueTask DisposeAsync()
                {
                    await this.DisposeAsyncCore().ConfigureAwait(false);
                    GC.SuppressFinalize(this);
                }

                protected virtual ValueTask DisposeAsyncCore() => default;
            }

            public class C : Base, IHostedService
            {
                private FileStream? f;

                public Task StartAsync(CancellationToken token)
                {
                    this.f = null;
                    return Task.CompletedTask;
                }

                public Task StopAsync(CancellationToken token)
                {
                    this.f?.Dispose();
                    return Task.CompletedTask;
                }

                protected override ValueTask DisposeAsyncCore() => base.DisposeAsyncCore();
            }
            """.AssertReplace("FileStream? f;", field)
               .AssertReplace("this.f = null;", start)
               .AssertReplace("this.f?.Dispose();", stop);
        RoslynAssert.Valid(Analyzer, code);
    }

    [Test]
    public static void IHostedService()
    {
        var code = @"
namespace N
{
    using System;
    using System.IO;
    using System.Threading;
    using System.Threading.Tasks;
    using Microsoft.Extensions.Hosting;

    class C : IHostedService
    {
        private IDisposable? disposable;

        public Task StartAsync(CancellationToken token)
        {
            this.disposable = File.OpenRead(string.Empty);
            return Task.CompletedTask;
        }

        public Task StopAsync(CancellationToken token)
        {
            this.disposable?.Dispose();
            return Task.CompletedTask;
        }
    }
}";
        RoslynAssert.Valid(Analyzer, code);
    }

    [Test]
    public static void IHostedServiceWhenAssignedInFieldInitializer()
    {
        var code = @"
namespace N
{
    using System.Threading;
    using System.Threading.Tasks;
    using Microsoft.Extensions.Hosting;

    public class C : IHostedService
    {
        private readonly SemaphoreSlim semaphore = new SemaphoreSlim(1);

        public Task StartAsync(CancellationToken cancellationToken)
        {
            return Task.CompletedTask;
        }

        public Task StopAsync(CancellationToken cancellationToken)
        {
            this.semaphore.Dispose();
            return Task.CompletedTask;
        }
    }
}";
        RoslynAssert.Valid(Analyzer, code);
    }

    [Test]
    public static void IHostedServiceWhenAssignedInConstructor()
    {
        var code = @"
namespace N
{
    using System.Threading;
    using System.Threading.Tasks;
    using Microsoft.Extensions.Hosting;

    public class C : IHostedService
    {
        private readonly SemaphoreSlim semaphore;

        public C()
        {
            this.semaphore = new SemaphoreSlim(1);
        }

        public Task StartAsync(CancellationToken cancellationToken)
        {
            return Task.CompletedTask;
        }

        public Task StopAsync(CancellationToken cancellationToken)
        {
            this.semaphore.Dispose();
            return Task.CompletedTask;
        }
    }
}";
        RoslynAssert.Valid(Analyzer, code);
    }

    [Test]
    public static void IHostedServiceWhenAssignedInPropertyInitializer()
    {
        var code = @"
namespace N
{
    using System.Threading;
    using System.Threading.Tasks;
    using Microsoft.Extensions.Hosting;

    public class C : IHostedService
    {
        public SemaphoreSlim Semaphore { get; } = new SemaphoreSlim(1);

        public Task StartAsync(CancellationToken cancellationToken)
        {
            return Task.CompletedTask;
        }

        public Task StopAsync(CancellationToken cancellationToken)
        {
            this.Semaphore.Dispose();
            return Task.CompletedTask;
        }
    }
}";
        RoslynAssert.Valid(Analyzer, code);
    }

    [Test]
    public static void IHostedServiceWhenStopAsyncIsInOtherPart()
    {
        var part1 = @"
namespace N
{
    using System.Threading;

    public partial class C
    {
        private readonly SemaphoreSlim semaphore = new SemaphoreSlim(1);
    }
}";
        var part2 = @"
namespace N
{
    using System.Threading;
    using System.Threading.Tasks;
    using Microsoft.Extensions.Hosting;

    public partial class C : IHostedService
    {
        public Task StartAsync(CancellationToken cancellationToken)
        {
            return Task.CompletedTask;
        }

        public Task StopAsync(CancellationToken cancellationToken)
        {
            this.semaphore.Dispose();
            return Task.CompletedTask;
        }
    }
}";
        RoslynAssert.Valid(Analyzer, part1, part2);
    }

    [Test]
    public static void WhenImplementingIAsyncDisposable()
    {
        var code = @"
namespace N
{
    using System;
    using System.IO;
    using System.Threading.Tasks;

    public class C : IAsyncDisposable
    {
        private readonly IAsyncDisposable disposable = File.OpenRead(string.Empty);

        public async ValueTask DisposeAsync()
        {
            await this.disposable.DisposeAsync();
        }
    }
}";
        RoslynAssert.Valid(Analyzer, code);
    }
}
