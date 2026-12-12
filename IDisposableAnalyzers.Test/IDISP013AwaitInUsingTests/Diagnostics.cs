namespace IDisposableAnalyzers.Test.IDISP013AwaitInUsingTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static class Diagnostics
{
    private static readonly ReturnValueAnalyzer Analyzer = new();
    private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP013AwaitInUsing);

    [Test]
    public static void WebClientDownloadStringTaskAsync()
    {
        var code = """
            #pragma warning disable SYSLIB0014
            namespace N
            {
                using System.Net;
                using System.Threading.Tasks;

                public class C
                {
                    public Task<string> M()
                    {
                        using (var client = new WebClient())
                        {
                            return ↓client.DownloadStringTaskAsync(string.Empty);
                        }
                    }
                }
            }
            """;
        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
    }

    [Test]
    public static void ConditionalWithOneAsyncBranch()
    {
        var code = """
            namespace N
            {
                using System.IO;
                using System.Threading.Tasks;

                public class C
                {
                    public Task<int> M(bool b)
                    {
                        using var stream = File.OpenRead(string.Empty);
                        return ↓b ? stream.ReadAsync(new byte[1], 0, 1) : Task.FromResult(0);
                    }
                }
            }
            """;
        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
    }

    [Test]
    public static void ValueTask()
    {
        var code = """
            namespace N
            {
                using System.Threading.Tasks;

                public static class C
                {
                    public static ValueTask<int> MAsync()
                    {
                        using (System.IO.File.OpenRead(string.Empty))
                        {
                            return ↓InnerAsync();
                        }
                    }

                    private static async ValueTask<int> InnerAsync()
                    {
                        await Task.Delay(10).ConfigureAwait(false);
                        return 1;
                    }
                }
            }
            """;
        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
    }

    [Test]
    public static void UsingDeclaration()
    {
        var code = """
            namespace N
            {
                using System.Threading.Tasks;

                public static class C
                {
                    public static ValueTask<int> MAsync()
                    {
                        using var file = System.IO.File.OpenRead(string.Empty);
                        return ↓InnerAsync();
                    }

                    private static async ValueTask<int> InnerAsync()
                    {
                        await Task.Delay(10).ConfigureAwait(false);
                        return 1;
                    }
                }
            }
            """;
        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
    }

    [Test]
    public static void UsingDeclarationInner()
    {
        var code = """
            namespace N
            {
                using System.Threading.Tasks;

                public static class C
                {
                    public static ValueTask<int> MAsync()
                    {
                        using var file = System.IO.File.OpenRead(string.Empty);
                        while (true)
                        {
                            return ↓InnerAsync();
                        }
                    }

                    private static async ValueTask<int> InnerAsync()
                    {
                        await Task.Delay(10).ConfigureAwait(false);
                        return 1;
                    }
                }
            }
            """;
        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
    }

    [Test]
    public static void LocalTask()
    {
        var code = """
            #pragma warning disable SYSLIB0014
            namespace N
            {
                using System.Net;
                using System.Threading.Tasks;

                public class C
                {
                    public Task<string> M()
                    {
                        using (var client = new WebClient())
                        {
                            var task = client.DownloadStringTaskAsync(string.Empty);
                            return ↓task;
                        }
                    }
                }
            }
            """;
        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
    }

    [Test]
    public static void TaskCompletionSourceTask()
    {
        var code = """
            #pragma warning disable SYSLIB0014
            namespace N
            {
                using System.Net;
                using System.Threading.Tasks;

                public class C
                {
                    static Task M()
                    {
                        var tcs = new TaskCompletionSource<bool>();
                        using (var client = new WebClient())
                        {
                            return ↓tcs.Task;
                        }
                    }
                }
            }
            """;
        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
    }

    [Test]
    public static void LocalFunctionWithOwnUsingDeclaration()
    {
        var code = """
            namespace N
            {
                using System.IO;
                using System.Threading.Tasks;

                public class C
                {
                    public async Task M()
                    {
                        using var stream = File.OpenRead(string.Empty);
                        await FlushAsync();

                        static Task FlushAsync()
                        {
                            using var s = File.OpenRead(string.Empty);
                            return ↓s.FlushAsync();
                        }
                    }
                }
            }
            """;
        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
    }

    [Test]
    public static void LambdaWithOwnUsingDeclaration()
    {
        var code = """
            namespace N
            {
                using System;
                using System.IO;
                using System.Threading.Tasks;

                public class C
                {
                    public Func<Task<int>> M()
                    {
                        return () =>
                        {
                            using var stream = File.OpenRead(string.Empty);
                            return ↓stream.ReadAsync(new byte[1], 0, 1);
                        };
                    }
                }
            }
            """;
        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
    }

    [Test]
    public static void LambdaWithOwnUsingStatement()
    {
        var code = """
            namespace N
            {
                using System;
                using System.IO;
                using System.Threading.Tasks;

                public class C
                {
                    public Func<Task<int>> M()
                    {
                        return () =>
                        {
                            using (var stream = File.OpenRead(string.Empty))
                            {
                                return ↓stream.ReadAsync(new byte[1], 0, 1);
                            }
                        };
                    }
                }
            }
            """;
        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
    }

    [TestCase("new ValueTask<int>(stream.ReadAsync(new byte[1], 0, 1))")]
    [TestCase("new(stream.ReadAsync(new byte[1], 0, 1))")]
    public static void NewValueTaskWrappingPendingTask(string expression)
    {
        var code = """
            namespace N
            {
                using System.IO;
                using System.Threading.Tasks;

                public class C
                {
                    public ValueTask<int> M()
                    {
                        using var stream = File.OpenRead(string.Empty);
                        return ↓new ValueTask<int>(stream.ReadAsync(new byte[1], 0, 1));
                    }
                }
            }
            """.AssertReplace("new ValueTask<int>(stream.ReadAsync(new byte[1], 0, 1))", expression);
        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
    }

    [TestCase("private static Task<int> task = Task.FromResult(1);")]
    [TestCase("private static Task<int> task { get; set; } = Task.FromResult(1);")]
    [TestCase("private readonly Task<int> task = Task.FromResult(1);")]
    [TestCase("private static Task<int> task => Task.Run(() => 1);")]
    public static void MemberThatIsNotStaticReadonly(string member)
    {
        var code = """
            namespace N
            {
                using System.IO;
                using System.Threading.Tasks;

                public class C
                {
                    MEMBER

                    public Task<int> M()
                    {
                        using var stream = File.OpenRead(string.Empty);
                        return ↓task;
                    }
                }
            }
            """.AssertReplace("MEMBER", member);
        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
    }
}
