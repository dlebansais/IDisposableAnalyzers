namespace IDisposableAnalyzers.Test.IDISP012PropertyShouldNotReturnCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    private static readonly ReturnValueAnalyzer Analyzer = new();
    private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP012PropertyShouldNotReturnCreated);

    [Test]
    public static void ReturnFileOpenReadGetBody()
    {
        var code = @"
namespace N
{
    using System.IO;

    public sealed class C
    {
        public Stream P
        {
            get
            {
                return ↓File.OpenRead(string.Empty);
            }
        }
    }
}";
        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
    }

    [Test]
    public static void ReturnFileOpenReadExpressionBody()
    {
        var code = @"
namespace N
{
    using System.IO;

    public sealed class C
    {
        public Stream P => ↓File.OpenRead(string.Empty);
    }
}";
        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
    }

    [Test]
    public static void ReturnFileOpenReadGetExpressionBody()
    {
        var code = @"
namespace N
{
    using System.IO;

    public sealed class C
    {
        public Stream P
        {
            get => ↓File.OpenRead(string.Empty);
        }
    }
}";
        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
    }

    [Test]
    public static void IndexerReturnFileOpenReadGetBody()
    {
        var code = """
            namespace N
            {
                using System.IO;

                public sealed class C
                {
                    public Stream this[int index]
                    {
                        get
                        {
                            return ↓File.OpenRead(string.Empty);
                        }
                    }
                }
            }
            """;
        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
    }

    [Test]
    public static void IndexerReturnFileOpenReadExpressionBody()
    {
        var code = """
            namespace N
            {
                using System.IO;

                public sealed class C
                {
                    public Stream this[int index] => ↓File.OpenRead(string.Empty);
                }
            }
            """;
        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
    }

    [Test]
    public static void IndexerReturnFileOpenReadGetExpressionBody()
    {
        var code = """
            namespace N
            {
                using System.IO;

                public sealed class C
                {
                    public Stream this[int index]
                    {
                        get => ↓File.OpenRead(string.Empty);
                    }
                }
            }
            """;
        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
    }

    [Test]
    public static void PartialIndexerReturnFileOpenReadExpressionBody()
    {
        var code = """
            namespace N
            {
                using System.IO;

                public sealed partial class C
                {
                    public partial Stream this[int index] { get; }
                }

                public sealed partial class C
                {
                    public partial Stream this[int index] => ↓File.OpenRead(string.Empty);
                }
            }
            """;
        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
    }
}
