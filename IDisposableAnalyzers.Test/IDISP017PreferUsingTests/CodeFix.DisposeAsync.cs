namespace IDisposableAnalyzers.Test.IDISP017PreferUsingTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class CodeFix
{
    [Test]
    public static void LocalDisposeAsync()
    {
        var before = """
            namespace N;

            using System.IO;
            using System.Threading.Tasks;

            public sealed class C
            {
                public async Task M()
                {
                    var stream = File.OpenRead(string.Empty);
                    var b = stream.ReadByte();
                    await ↓stream.DisposeAsync();
                }
            }
            """;

        var after = """
            namespace N;

            using System.IO;
            using System.Threading.Tasks;

            public sealed class C
            {
                public async Task M()
                {
                    await using (var stream = File.OpenRead(string.Empty))
                    {
                        var b = stream.ReadByte();
                    }
                }
            }
            """;
        RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
    }

    [Test]
    public static void LocalDisposeAsyncConfigureAwait()
    {
        var before = """
            namespace N;

            using System.IO;
            using System.Threading.Tasks;

            public sealed class C
            {
                public async Task M()
                {
                    var stream = File.OpenRead(string.Empty);
                    var b = stream.ReadByte();
                    await ↓stream.DisposeAsync().ConfigureAwait(false);
                }
            }
            """;

        var after = """
            namespace N;

            using System.IO;
            using System.Threading.Tasks;

            public sealed class C
            {
                public async Task M()
                {
                    var stream = File.OpenRead(string.Empty);
                    await using (stream.ConfigureAwait(false))
                    {
                        var b = stream.ReadByte();
                    }
                }
            }
            """;
        RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
    }

    [Test]
    public static void LocalDisposeAsyncUsedAfter()
    {
        var before = """
            namespace N;

            using System.IO;
            using System.Threading.Tasks;

            public sealed class C
            {
                public async Task<int> M()
                {
                    var stream = File.OpenRead(string.Empty);
                    var b = stream.ReadByte();
                    await ↓stream.DisposeAsync().ConfigureAwait(false);
                    return b;
                }
            }
            """;

        var after = """
            namespace N;

            using System.IO;
            using System.Threading.Tasks;

            public sealed class C
            {
                public async Task<int> M()
                {
                    int b;
                    var stream = File.OpenRead(string.Empty);
                    await using (stream.ConfigureAwait(false))
                    {
                        b = stream.ReadByte();
                    }

                    return b;
                }
            }
            """;
        RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
    }

    [Test]
    public static void InitializedLocalDisposeAsyncInFinally()
    {
        var before = """
            namespace N;

            using System.IO;
            using System.Threading.Tasks;

            public sealed class C
            {
                public async Task M()
                {
                    var stream = File.OpenRead(string.Empty);
                    try
                    {
                        var b = stream.ReadByte();
                    }
                    finally
                    {
                        await ↓stream.DisposeAsync();
                    }
                }
            }
            """;

        var after = """
            namespace N;

            using System.IO;
            using System.Threading.Tasks;

            public sealed class C
            {
                public async Task M()
                {
                    await using (var stream = File.OpenRead(string.Empty))
                    {
                        var b = stream.ReadByte();
                    }
                }
            }
            """;
        RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
    }

    [Test]
    public static void InitializedLocalDisposeAsyncConfigureAwaitInFinally()
    {
        var before = """
            namespace N;

            using System.IO;
            using System.Threading.Tasks;

            public sealed class C
            {
                public async Task M()
                {
                    var stream = File.OpenRead(string.Empty);
                    try
                    {
                        var b = stream.ReadByte();
                    }
                    finally
                    {
                        await ↓stream.DisposeAsync().ConfigureAwait(false);
                    }
                }
            }
            """;

        var after = """
            namespace N;

            using System.IO;
            using System.Threading.Tasks;

            public sealed class C
            {
                public async Task M()
                {
                    var stream = File.OpenRead(string.Empty);
                    await using (stream.ConfigureAwait(false))
                    {
                        var b = stream.ReadByte();
                    }
                }
            }
            """;
        RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
    }

    [Test]
    public static void AssignedInTryDisposeAsyncInFinally()
    {
        var before = """
            namespace N;

            using System.IO;
            using System.Threading.Tasks;

            public sealed class C
            {
                public async Task M()
                {
                    FileStream stream = null;
                    try
                    {
                        stream = File.OpenRead(string.Empty);
                        var b = stream.ReadByte();
                    }
                    finally
                    {
                        await ↓stream.DisposeAsync();
                    }
                }
            }
            """;

        var after = """
            namespace N;

            using System.IO;
            using System.Threading.Tasks;

            public sealed class C
            {
                public async Task M()
                {
                    await using (var stream = File.OpenRead(string.Empty))
                    {
                        var b = stream.ReadByte();
                    }
                }
            }
            """;
        RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
    }

    [Test]
    public static void AssignedInTryDisposeAsyncConfigureAwaitInFinally()
    {
        var before = """
            namespace N;

            using System.IO;
            using System.Threading.Tasks;

            public sealed class C
            {
                public async Task M()
                {
                    FileStream stream = null;
                    try
                    {
                        stream = File.OpenRead(string.Empty);
                        var b = stream.ReadByte();
                    }
                    finally
                    {
                        await ↓stream.DisposeAsync().ConfigureAwait(true);
                    }
                }
            }
            """;

        var after = """
            namespace N;

            using System.IO;
            using System.Threading.Tasks;

            public sealed class C
            {
                public async Task M()
                {
                    FileStream stream = File.OpenRead(string.Empty);
                    await using (stream.ConfigureAwait(true))
                    {
                        var b = stream.ReadByte();
                    }
                }
            }
            """;
        RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
    }

    [Test]
    public static void DisposeAsyncConfigureAwaitAddsUsingDirective()
    {
        var before = """
            namespace N
            {
                using System.IO;

                public sealed class C
                {
                    public async System.Threading.Tasks.Task M()
                    {
                        var stream = File.OpenRead(string.Empty);
                        var b = stream.ReadByte();
                        await ↓stream.DisposeAsync().ConfigureAwait(false);
                    }
                }
            }
            """;

        var after = """
            namespace N
            {
                using System.IO;
                using System.Threading.Tasks;

                public sealed class C
                {
                    public async System.Threading.Tasks.Task M()
                    {
                        var stream = File.OpenRead(string.Empty);
                        await using (stream.ConfigureAwait(false))
                        {
                            var b = stream.ReadByte();
                        }
                    }
                }
            }
            """;
        RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
    }
}
