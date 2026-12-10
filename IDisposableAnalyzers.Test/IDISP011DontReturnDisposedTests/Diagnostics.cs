namespace IDisposableAnalyzers.Test.IDISP011DontReturnDisposedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    private static readonly ReturnValueAnalyzer Analyzer = new();
    private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP011DontReturnDisposed);

    [Test]
    public static void ReturnFileOpenReadFromUsing()
    {
        var code = @"
namespace N
{
    using System.IO;

    public sealed class C
    {
        public object M()
        {
            using (var stream = File.OpenRead(string.Empty))
            {
                return ↓stream;
            }
        }
    }
}";
        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
    }

    [Test]
    public static void ReturnFileOpenReadFromUsingDeclaration()
    {
        var code = @"
namespace N
{
    using System.IO;

    public sealed class C
    {
        public object M()
        {
            using var stream = File.OpenRead(string.Empty);
            return ↓stream;
        }
    }
}";
        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
    }

    [Test]
    public static void ReturnFileOpenReadDisposed()
    {
        var code = @"
namespace N
{
    using System.IO;

    public sealed class C
    {
        public object M()
        {
            var stream = File.OpenRead(string.Empty);
            stream.Dispose();
            return ↓stream;
        }
    }
}";
        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
    }

    [Test]
    public static void ReturnLazyFromUsing()
    {
        var code = @"
namespace N
{
    using System.Collections.Generic;
    using System.IO;

    public class C
    {
        public IEnumerable<string> F()
        {
            using(var reader = File.OpenText(string.Empty))
                return Use(↓reader);
        }

        IEnumerable<string> Use(TextReader reader)
        {
            string? line;
            while((line = reader.ReadLine()) != null)
            {
                yield return line;
            }
        }
    }
}";
        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
    }

    [Test]
    public static void ReturnLazyFromUsingNested()
    {
        var code = @"
namespace N
{
    using System;
    using System.Collections.Generic;
    using System.IO;

    public class C
    {
        public IEnumerable<string> F()
        {
            using (var reader = File.OpenText(string.Empty))
                return Use(↓reader);
        }

        private IEnumerable<string> Use(TextReader reader)
        {
            if (reader == null)
            {
                throw new ArgumentNullException();
            }

            return UseCore(reader);
        }

        private IEnumerable<string> UseCore(TextReader reader)
        {
            string? line;
            while ((line = reader.ReadLine()) != null)
            {
                yield return line;
            }
        }
    }
}";
        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
    }

    [Test]
    public static void ReturnFromTryDisposedInFinally()
    {
        var code = @"
namespace N
{
    using System.IO;

    public class C
    {
        public MemoryStream M()
        {
            var ms = new MemoryStream();
            try
            {
                return ↓ms;
            }
            finally
            {
                ms.Dispose();
            }
        }
    }
}";
        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
    }

    [Test]
    public static void ReturnFromTryDisposedInFinallyWithConditionalAccess()
    {
        var code = @"
namespace N
{
    using System.IO;

    public class C
    {
        public MemoryStream? M()
        {
            MemoryStream? ms = new MemoryStream();
            try
            {
                return ↓ms;
            }
            finally
            {
                ms?.Dispose();
            }
        }
    }
}";
        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
    }

    [Test]
    public static void ReturnFromTryAfterUseDisposedInFinally()
    {
        var code = @"
namespace N
{
    using System.IO;

    public sealed class C
    {
        public MemoryStream M()
        {
            var stream = new MemoryStream();
            try
            {
                stream.WriteByte(1);
                return ↓stream;
            }
            finally
            {
                stream.Dispose();
            }
        }
    }
}";
        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
    }

    [Test]
    public static void ReturnAsyncDisposableFromAwaitUsing()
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

            using System.Threading.Tasks;

            public static class C
            {
                public static async Task<AsyncOnly> M()
                {
                    await using var x = new AsyncOnly();
                    await Task.Yield();
                    return ↓x;
                }
            }
            """;

        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, asyncOnly, code);
    }
}
