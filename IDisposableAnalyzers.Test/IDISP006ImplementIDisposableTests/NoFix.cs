namespace IDisposableAnalyzers.Test.IDISP006ImplementIDisposableTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static class NoFix
{
    private static readonly FieldAndPropertyDeclarationAnalyzer Analyzer = new();
    private static readonly ImplementIDisposableFix Fix = new();
    private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP006ImplementIDisposable);

    [Test]
    public static void FieldWhenInterfaceIsMissing()
    {
        var code = @"
namespace N
{
    using System.IO;

    public class C
    {
        ↓private readonly Stream stream = File.OpenRead(string.Empty);

        public void Dispose()
        {
        }
    }
}";

        RoslynAssert.NoFix(Analyzer, Fix, ExpectedDiagnostic, code);
    }

    [Test]
    public static void PropertyWhenInterfaceIsMissing()
    {
        var code = @"
namespace N
{
    using System.IO;

    public class C
    {
        ↓public Stream Stream { get; } = File.OpenRead(string.Empty);

        public void Dispose()
        {
        }
    }
}";

        RoslynAssert.NoFix(Analyzer, Fix, ExpectedDiagnostic, code);
    }

    [TestCase("private readonly AsyncOnly f = new AsyncOnly();")]
    [TestCase("public AsyncOnly P { get; } = new AsyncOnly();")]
    public static void AsyncDisposableMember(string member)
    {
        var asyncOnly = """
            namespace N;

            using System;
            using System.Threading.Tasks;

            public sealed class AsyncOnly : IAsyncDisposable
            {
                public ValueTask DisposeAsync() => ValueTask.CompletedTask;
            }
            """;

        var code = """
            namespace N;

            public sealed class C
            {
                ↓private readonly AsyncOnly f = new AsyncOnly();
            }
            """.AssertReplace("private readonly AsyncOnly f = new AsyncOnly();", member);

        RoslynAssert.NoFix(Analyzer, Fix, ExpectedDiagnostic.WithMessage("Implement IAsyncDisposable"), [asyncOnly, code]);
    }

    [Test]
    public static void AsyncDisposablePrimaryConstructorParameter()
    {
        var code = """
            namespace N
            {
                using System;
                using System.Threading.Tasks;
                using IDisposableAnalyzers;

                public sealed class AsyncOnly : IAsyncDisposable
                {
                    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
                }

                public sealed class C(↓[AcquireOwnership] AsyncOnly a)
                {
                    public AsyncOnly M() => a;
                }
            }

            """;

        RoslynAssert.NoFix(Analyzer, Fix, ExpectedDiagnostic.WithMessage("Implement IAsyncDisposable"), [code + OwnershipTransferTests.AttributeCode.Attribute]);
    }
}
