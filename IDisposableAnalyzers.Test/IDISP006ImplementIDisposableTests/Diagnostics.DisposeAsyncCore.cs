namespace IDisposableAnalyzers.Test.IDISP006ImplementIDisposableTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    private const string BothBaseCode = """
        namespace N;

        using System;
        using System.Threading.Tasks;

        public class BothBase : IDisposable, IAsyncDisposable
        {
            public void Dispose()
            {
                this.Dispose(true);
                GC.SuppressFinalize(this);
            }

            public async ValueTask DisposeAsync()
            {
                await this.DisposeAsyncCore().ConfigureAwait(false);
                this.Dispose(false);
                GC.SuppressFinalize(this);
            }

            protected virtual void Dispose(bool disposing)
            {
            }

            protected virtual ValueTask DisposeAsyncCore() => default;
        }
        """;

    // Dispose of the base type does not dispose the field.
    [Test]
    public static void DisposableFieldDisposedOnlyInOverrideOfDisposeAsyncCoreWhenBaseImplementsBoth()
    {
        var code = """
            namespace N;

            using System.Threading.Tasks;

            public class C : BothBase
            {
                ↓private readonly Both f = new Both();

                protected override async ValueTask DisposeAsyncCore()
                {
                    await this.f.DisposeAsync().ConfigureAwait(false);
                    await base.DisposeAsyncCore().ConfigureAwait(false);
                }
            }
            """;

        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic.WithMessage("Implement IDisposable"), Types, BothBaseCode, code);
    }

    [Test]
    public static void MixedTupleDisposedOnlyInOverrideOfDisposeAsyncCoreWhenBaseImplementsBoth()
    {
        var code = """
            namespace N;

            using System.Threading.Tasks;

            public class C : BothBase
            {
                ↓private readonly (AsyncOnly A, Both B) f = (new AsyncOnly(), new Both());

                protected override async ValueTask DisposeAsyncCore()
                {
                    await this.f.A.DisposeAsync().ConfigureAwait(false);
                    await this.f.B.DisposeAsync().ConfigureAwait(false);
                    await base.DisposeAsyncCore().ConfigureAwait(false);
                }
            }
            """;

        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic.WithMessage("Implement IDisposable"), Types, BothBaseCode, code);
    }

    [Test]
    public static void AsyncOnlyFieldDisposedInDisposeAsyncCoreThatDisposeAsyncDoesNotCall()
    {
        var code = """
            namespace N;

            using System;
            using System.Threading.Tasks;

            public class Base : IAsyncDisposable
            {
                public ValueTask DisposeAsync() => default;

                protected virtual ValueTask DisposeAsyncCore() => default;
            }

            public class C : Base
            {
                ↓private readonly AsyncOnly f = new AsyncOnly();

                protected override ValueTask DisposeAsyncCore() => this.f.DisposeAsync();
            }
            """;

        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic.WithMessage("Implement IAsyncDisposable"), Types, code);
    }

    [Test]
    public static void AsyncOnlyFieldDisposedInDisposeAsyncCoreThatIsNotAnOverride()
    {
        var code = """
            namespace N;

            using System.Threading.Tasks;

            public class C : BothBase
            {
                ↓private readonly AsyncOnly f = new AsyncOnly();

                protected new virtual ValueTask DisposeAsyncCore() => this.f.DisposeAsync();
            }
            """;

        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic.WithMessage("Implement IAsyncDisposable"), Types, BothBaseCode, code);
    }
}
