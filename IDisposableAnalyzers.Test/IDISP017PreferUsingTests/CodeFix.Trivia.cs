namespace IDisposableAnalyzers.Test.IDISP017PreferUsingTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

// The fix removes statements: their comments and directives must stay in the code.
internal static partial class CodeFix
{
    [Test]
    public static void KeepsCommentAndConditionBeforeDispose()
    {
        var before = """
            namespace N;

            using System.IO;

            public static class C
            {
                public static int M(string path)
                {
                    var stream = File.OpenRead(path);
                    var b = stream.ReadByte();
            #if TRACE_FILES
                            System.Console.WriteLine(path);
            #endif
                    // Close before the file is deleted.
                    ↓stream.Dispose();
                    File.Delete(path);
                    return b;
                }
            }
            """;

        var after = """
            namespace N;

            using System.IO;

            public static class C
            {
                public static int M(string path)
                {
                    int b;
                    using (var stream = File.OpenRead(path))
                    {
                        b = stream.ReadByte();
            #if TRACE_FILES
                            System.Console.WriteLine(path);
            #endif
                        // Close before the file is deleted.
                    }

                    File.Delete(path);
                    return b;
                }
            }
            """;
        RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
    }

    [Test]
    public static void KeepsEndRegionBeforeDispose()
    {
        var before = """
            namespace N;

            using System.IO;

            public static class C
            {
                public static void M(string path)
                {
                    var stream = File.OpenRead(path);
                    #region Read
                    stream.ReadByte();
                    #endregion
                    ↓stream.Dispose();
                }
            }
            """;

        var after = """
            namespace N;

            using System.IO;

            public static class C
            {
                public static void M(string path)
                {
                    using (var stream = File.OpenRead(path))
                    {
                        #region Read
                        stream.ReadByte();
                        #endregion
                    }
                }
            }
            """;
        RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
    }

    [Test]
    public static void MovesRegionOfDisposeAfterUsing()
    {
        var before = """
            namespace N;

            using System.IO;

            public static class C
            {
                public static void M(string path)
                {
                    var stream = File.OpenRead(path);
                    stream.ReadByte();
                    #region Close
                    // The file is deleted below.
                    ↓stream.Dispose();
                    #endregion
                    File.Delete(path);
                }
            }
            """;

        var after = """
            namespace N;

            using System.IO;

            public static class C
            {
                public static void M(string path)
                {
                    using (var stream = File.OpenRead(path))
                    {
                        stream.ReadByte();
                    }

                    #region Close
                    // The file is deleted below.
                    #endregion
                    File.Delete(path);
                }
            }
            """;
        RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
    }

    [Test]
    public static void KeepsRegionAroundUsing()
    {
        var before = """
            namespace N;

            using System.IO;

            public static class C
            {
                public static void M(string path)
                {
                    #region Read
                    var stream = File.OpenRead(path);
                    stream.ReadByte();
                    #endregion
                    ↓stream.Dispose();
                    File.Delete(path);
                }
            }
            """;

        var after = """
            namespace N;

            using System.IO;

            public static class C
            {
                public static void M(string path)
                {
                    #region Read
                    using (var stream = File.OpenRead(path))
                    {
                        stream.ReadByte();
                    }
                    #endregion
                    File.Delete(path);
                }
            }
            """;
        RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
    }

    [Test]
    public static void KeepsTrailingComments()
    {
        var before = """
            namespace N;

            using System.IO;

            public static class C
            {
                public static int M(string path)
                {
                    // Open.
                    var stream = File.OpenRead(path); // Opened.
                    var b = stream.ReadByte(); // The first byte.
                    ↓stream.Dispose(); // Closed.
                    return b;
                }
            }
            """;

        var after = """
            namespace N;

            using System.IO;

            public static class C
            {
                public static int M(string path)
                {
                    int b;
                    // Open.
                    using (var stream = File.OpenRead(path)) // Opened.
                    {
                        b = stream.ReadByte(); // The first byte.
                    } // Closed.
                    return b;
                }
            }
            """;
        RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
    }

    [Test]
    public static void KeepsCommentsWhenNoStatementBeforeDispose()
    {
        var before = """
            namespace N;

            using System.IO;

            public static class C
            {
                public static void M(string path)
                {
                    var stream = File.OpenRead(path);
                    // Only creates the file.
                    ↓stream // Closed.
                        .Dispose();
                }
            }
            """;

        var after = """
            namespace N;

            using System.IO;

            public static class C
            {
                public static void M(string path)
                {
                    using (var stream = File.OpenRead(path))
                    {
                        // Only creates the file.
                        // Closed.
                    }
                }
            }
            """;
        RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
    }

    [Test]
    public static void KeepsTriviaOfDeclarationWithoutInitializer()
    {
        var before = """
            namespace N;

            using System.IO;

            public static class C
            {
                public static int M(string path)
                {
                    var stream = File.OpenRead(path);
                    // The result.
                    int a;
                    #region Read
                    int b;
                    #endregion
                    a = stream.ReadByte();
                    b = stream.ReadByte();
                    ↓stream.Dispose();
                    return a + b;
                }
            }
            """;

        var after = """
            namespace N;

            using System.IO;

            public static class C
            {
                public static int M(string path)
                {
                    // The result.
                    int a;
                    int b;
                    using (var stream = File.OpenRead(path))
                    {
                        #region Read
                        #endregion
                        a = stream.ReadByte();
                        b = stream.ReadByte();
                    }

                    return a + b;
                }
            }
            """;
        RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
    }

    [Test]
    public static void DeclaresLocalAfterConditionBeforeDeclaration()
    {
        var before = """
            namespace N;

            using System.IO;

            public static class C
            {
                public static int M(string path)
                {
            #if !TRACE_FILES
                    File.Delete(path);
            #endif
                    var stream = File.OpenRead(path);
                    var b = stream.ReadByte();
                    ↓stream.Dispose();
                    return b;
                }
            }
            """;

        var after = """
            namespace N;

            using System.IO;

            public static class C
            {
                public static int M(string path)
                {
            #if !TRACE_FILES
                    File.Delete(path);
            #endif
                    int b;
                    using (var stream = File.OpenRead(path))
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
    public static void KeepsCommentsAndConditionsOfTryFinally()
    {
        var before = """
            namespace N;

            using System.IO;

            public static class C
            {
                public static void M(string path)
                {
                    // Open.
                    var stream = File.OpenRead(path); // Opened.
                    // Read.
                    try
                    {
                        stream.ReadByte();
                    }
                    // Always.
                    finally
                    {
                        // Close.
                        ↓stream.Dispose(); // Closed.
            #if TRACE_FILES
                                File.Delete(path);
            #endif
                    }
                }
            }
            """;

        var after = """
            namespace N;

            using System.IO;

            public static class C
            {
                public static void M(string path)
                {
                    // Open.
                    // Read.
                    using (var stream = File.OpenRead(path)) // Opened.
                    {
                        stream.ReadByte();
                        // Always.
                        // Close.
                        // Closed.
            #if TRACE_FILES
                                File.Delete(path);
            #endif
                    }
                }
            }
            """;
        RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
    }

    [Test]
    public static void KeepsCommentsAndConditionsOfAssignedInTry()
    {
        var before = """
            namespace N;

            using System.IO;

            public static class C
            {
                public static void M(string path)
                {
                    // No file yet.
                    FileStream stream = null;
            #if TRACE_FILES
                            System.Console.WriteLine(path);
            #endif
                    try
                    {
                        // Open.
                        stream = File.OpenRead(path); // Opened.
                        stream.ReadByte();
                    }
                    finally
                    {
                        ↓stream.Dispose();
                    }
                }
            }
            """;

        var after = """
            namespace N;

            using System.IO;

            public static class C
            {
                public static void M(string path)
                {
                    // No file yet.
                    using (var stream = File.OpenRead(path)) // Opened.
                    {
            #if TRACE_FILES
                            System.Console.WriteLine(path);
            #endif
                        // Open.
                        stream.ReadByte();
                    }
                }
            }
            """;
        RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
    }

    [Test]
    public static void KeepsCommentsOfConfiguredDisposeAsync()
    {
        var before = """
            namespace N;

            using System.IO;
            using System.Threading.Tasks;

            public static class C
            {
                public static async Task M(string path)
                {
                    // Open.
                    var stream = File.OpenRead(path); // Opened.
                    stream.ReadByte();
                    // Close.
                    await ↓stream.DisposeAsync().ConfigureAwait(false); // Closed.
                    File.Delete(path);
                }
            }
            """;

        var after = """
            namespace N;

            using System.IO;
            using System.Threading.Tasks;

            public static class C
            {
                public static async Task M(string path)
                {
                    // Open.
                    var stream = File.OpenRead(path); // Opened.
                    await using (stream.ConfigureAwait(false))
                    {
                        stream.ReadByte();
                        // Close.
                    } // Closed.
                    File.Delete(path);
                }
            }
            """;
        RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
    }

    [Test]
    public static void FixWhenDeclarationAndDisposeInSameCondition()
    {
        var before = """
            namespace N;

            using System.IO;

            public static class C
            {
                public static void M(string path)
                {
            #if !TRACE_FILES
                    var stream = File.OpenRead(path);
                    stream.ReadByte();
                    ↓stream.Dispose();
            #else
                            File.Delete(path);
            #endif
                }
            }
            """;

        var after = """
            namespace N;

            using System.IO;

            public static class C
            {
                public static void M(string path)
                {
            #if !TRACE_FILES
                    using (var stream = File.OpenRead(path))
                    {
                        stream.ReadByte();
                    }
            #else
                            File.Delete(path);
            #endif
                }
            }
            """;
        RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
    }

    [Test]
    public static void NoFixWhenOnlyDisposeInCondition()
    {
        var code = """
            namespace N;

            using System.IO;

            public static class C
            {
                public static void M(string path)
                {
                    var stream = File.OpenRead(path);
                    stream.ReadByte();
            #if !TRACE_FILES
                    ↓stream.Dispose();
            #endif
                }
            }
            """;
        RoslynAssert.NoFix(Analyzer, Fix, ExpectedDiagnostic, code);
    }

    [Test]
    public static void NoFixWhenOnlyDeclarationInCondition()
    {
        var code = """
            namespace N;

            using System.IO;

            public static class C
            {
                public static void M(string path)
                {
            #if !TRACE_FILES
                    var stream = File.OpenRead(path);
            #else
                            var stream = File.OpenRead("a");
            #endif
                    stream.ReadByte();
                    ↓stream.Dispose();
                }
            }
            """;
        RoslynAssert.NoFix(Analyzer, Fix, ExpectedDiagnostic, code);
    }

    [Test]
    public static void NoFixWhenOnlyDisposeInFinallyInCondition()
    {
        var code = """
            namespace N;

            using System.IO;

            public static class C
            {
                public static void M(string path)
                {
                    var stream = File.OpenRead(path);
                    try
                    {
                        stream.ReadByte();
                    }
                    finally
                    {
            #if !TRACE_FILES
                        ↓stream.Dispose();
            #endif
                    }
                }
            }
            """;
        RoslynAssert.NoFix(Analyzer, Fix, ExpectedDiagnostic, code);
    }
}
