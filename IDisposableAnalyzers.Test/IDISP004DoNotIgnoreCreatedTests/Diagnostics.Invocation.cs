namespace IDisposableAnalyzers.Test.IDISP004DoNotIgnoreCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    internal static class Invocation
    {
        private static readonly CreationAnalyzer Analyzer = new();
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP004DoNotIgnoreCreated);

        private const string DisposableCode = """
            namespace N
            {
                using System;

                public class Disposable : IDisposable
                {
                    public void Dispose()
                    {
                    }
                }
            }
            """;

        [TestCase("↓")]
        [TestCase("_ = ↓")]
        public static void DiscardFileOpenRead(string discard)
        {
            var code = """
                namespace N
                {
                    using System.IO;

                    public sealed class C
                    {
                        public void M()
                        {
                            ↓File.OpenRead(string.Empty);
                        }
                    }
                }
                """.AssertReplace("↓", discard);
            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }

        [Test]
        public static void ReturnFileOpenReadLength()
        {
            var code = """
                namespace N
                {
                    using System.IO;

                    public sealed class C
                    {
                        public long M(string name) => ↓File.OpenRead(name).Length;
                    }
                }
                """;
            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }

        [TestCase("public void M(string fileName) => ↓File.OpenRead(fileName);")]
        [TestCase("public C(string fileName) => ↓File.OpenRead(fileName);")]
        [TestCase("public string P { set => ↓File.OpenRead(value); }")]
        public static void FileOpenReadInVoidExpressionBody(string member)
        {
            var code = """
                namespace N
                {
                    using System.IO;

                    public sealed class C
                    {
                        public void M(string fileName) => ↓File.OpenRead(fileName);
                    }
                }
                """.AssertReplace("public void M(string fileName) => ↓File.OpenRead(fileName);", member);
            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }

        [Test]
        public static void FileOpenReadInVoidLocalFunctionExpressionBody()
        {
            var code = """
                namespace N
                {
                    using System.IO;

                    public sealed class C
                    {
                        public void M(string fileName)
                        {
                            Local();

                            void Local() => ↓File.OpenRead(fileName);
                        }
                    }
                }
                """;
            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }

        [Test]
        public static void FileOpenReadPassedIntoCtorOfNotDisposing()
        {
            var c1 = """
                namespace N
                {
                    using System.IO;

                    public class C1
                    {
                        private readonly Stream stream;

                        public C1(Stream stream)
                        {
                           this.stream = stream;
                        }
                    }
                }
                """;
            var code = """
                namespace N
                {
                    using System.IO;

                    public sealed class C
                    {
                        public C1 M()
                        {
                            return new C1(↓File.OpenRead(string.Empty));
                        }
                    }
                }
                """;
            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, c1, code);
        }

        [Test]
        public static void Generic()
        {
            var iDisposableOfT = """
                namespace N
                {
                    using System;
                 
                    public interface IDisposable<T> : IDisposable
                    {
                    }
                }
                """;

            var disposableOfT = """
                namespace N
                {
                    public sealed class Disposable<T> : IDisposable<T>
                    {
                        public void Dispose()
                        {
                        }
                    }
                }
                """;

            var factoryCode = """
                namespace N
                {
                    public class Factory
                    {
                        public static IDisposable<T> Create<T>() => new Disposable<T>();
                    }
                }
                """;

            var code = """
                namespace N
                {
                    public class C
                    {
                        public void M()
                        {
                            ↓Factory.Create<int>();
                        }
                    }
                }
                """;
            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, iDisposableOfT, disposableOfT, factoryCode, code);
        }

        [Test]
        public static void MethodCreatingDisposableExpressionBodyToString()
        {
            var code = """
                namespace N
                {
                    using System.IO;

                    public static class C
                    {
                        public static Stream Stream() => File.OpenRead(string.Empty);

                        public static long M()
                        {
                            return ↓Stream().Length;
                        }
                    }
                }
                """;
            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }

        [TestCase("this.Stream().ReadAsync(new byte[64], 0, 0)")]
        [TestCase("this.Stream()?.ReadAsync(new byte[64], 0, 0)")]
        [TestCase("Stream().ReadAsync(new byte[64], 0, 0)")]
        [TestCase("Stream()?.ReadAsync(new byte[64], 0, 0)")]
        public static void MethodCreatingDisposableExpressionBodyAsync(string expression)
        {
            var code = """
                #pragma warning disable CS8602
                namespace N
                {
                    using System.IO;
                    using System.Threading.Tasks;

                    public class C
                    {
                        public Stream Stream() => File.OpenRead(string.Empty);

                        public async Task<int> M() => await ↓Stream().ReadAsync(new byte[64], 0, 0);
                    }
                }
                """.AssertReplace("Stream().ReadAsync(new byte[64], 0, 0)", expression);

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }

        [TestCase("Stream.Length")]
        [TestCase("Stream?.Length")]
        [TestCase("this.Stream.Length")]
        [TestCase("this.Stream?.Length")]
        public static void PropertyCreatingDisposableExpressionBody(string expression)
        {
            var code = """
                namespace N
                {
                    using System.IO;

                    public class C
                    {
                        public Stream Stream => File.OpenRead(string.Empty);

                        public long? M() => ↓this.Stream.Length;
                    }
                }
                """.AssertReplace("this.Stream.Length", expression);

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }

        [TestCase("this.Stream.ReadAsync(new byte[64], 0, 0)")]
        [TestCase("this.Stream?.ReadAsync(new byte[64], 0, 0)")]
        [TestCase("Stream.ReadAsync(new byte[64], 0, 0)")]
        [TestCase("Stream?.ReadAsync(new byte[64], 0, 0)")]
        public static void PropertyCreatingDisposableExpressionBodyAsync(string expression)
        {
            var code = """
                #pragma warning disable CS8602
                namespace N
                {
                    using System.IO;
                    using System.Threading.Tasks;

                    public class C
                    {
                        public Stream Stream => File.OpenRead(string.Empty);

                        public async Task<int> M() => await ↓Stream.ReadAsync(new byte[64], 0, 0);
                    }
                }
                """.AssertReplace("Stream.ReadAsync(new byte[64], 0, 0)", expression);

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }

        [TestCase("Stream.Length")]
        [TestCase("Stream?.Length")]
        public static void StaticPropertyCreatingDisposableExpressionBody(string expression)
        {
            var code = """
                namespace N
                {
                    using System.IO;

                    public static class C
                    {
                        public static Stream Stream => File.OpenRead(string.Empty);

                        public static long? M() => ↓Stream.Length;
                    }
                }
                """.AssertReplace("Stream.Length", expression);
            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }

        [Test]
        public static void NoFixForArgument()
        {
            var code = """
                namespace N
                {
                    using System.IO;

                    public class C
                    {
                        internal static string? M1()
                        {
                            return M2(↓File.OpenRead(string.Empty));
                        }

                        private static string? M2(Stream stream) => stream.ToString();
                    }
                }
                """;

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }

        [Test]
        public static void FactoryMethodNewDisposable()
        {
            var code = """
                namespace N
                {
                    public sealed class C
                    {
                        public void M()
                        {
                            ↓Create();
                        }

                        private static Disposable Create()
                        {
                            return new Disposable();
                        }
                    }
                }
                """;
            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, DisposableCode, code);
        }

        [Test]
        public static void FactoryConstrainedGeneric()
        {
            var factoryCode = """
                namespace N
                {
                    using System;

                    public class Factory
                    {
                        public static T Create<T>() where T : IDisposable, new() => new T();
                    }
                }
                """;

            var code = """
                namespace N
                {
                    public class C
                    {
                        public void M()
                        {
                            ↓Factory.Create<Disposable>();
                        }
                    }
                }
                """;
            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, factoryCode, DisposableCode, code);
        }

        [Test]
        public static void WithOptionalParameter()
        {
            var code = """
                namespace N
                {
                    using System;
                    using System.Collections.Generic;

                    public class C
                    {
                        public C(IDisposable disposable)
                        {
                            ↓M(disposable);
                        }

                        private static IDisposable M(IDisposable disposable, List<IDisposable>? list = null)
                        {
                            if (list == null)
                            {
                                list = new List<IDisposable>();
                            }

                            if (list.Contains(disposable))
                            {
                                return new Disposable();
                            }

                            list.Add(disposable);
                            return M(disposable, list);
                        }
                    }
                }
                """;
            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, DisposableCode, code);
        }

        [Test]
        public static void DiscardFileOpenRead()
        {
            var code = """
                namespace N
                {
                    using System.IO;

                    public sealed class C
                    {
                        public C()
                        {
                            _ = ↓File.OpenRead(string.Empty);
                        }
                    }
                }
                """;
            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }

        [Test]
        public static void AwaitAwaitHttpClientGetAsync()
        {
            var code = """
                namespace N;

                using System.Net.Http;
                using System.Threading.Tasks;

                public class Issue248
                {
                    private static readonly HttpClient Client = new();

                    public static async Task<string> M()
                    {
                        string versions = await (await ↓Client.GetAsync("versions")).Content.ReadAsStringAsync();
                        return versions;
                    }
                }
                """;
            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }

        [TestCase("await ↓OpenAsync(fileName);")]
        [TestCase("await ↓OpenAsync(fileName).ConfigureAwait(false);")]
        public static void AwaitTaskOfStreamAsStatement(string statement)
        {
            var code = """
                namespace N
                {
                    using System.IO;
                    using System.Threading.Tasks;

                    public sealed class C
                    {
                        public async Task M(string fileName)
                        {
                            await ↓OpenAsync(fileName);
                        }

                        private static async Task<Stream> OpenAsync(string fileName)
                        {
                            await Task.Delay(1);
                            return File.OpenRead(fileName);
                        }
                    }
                }
                """.AssertReplace("await ↓OpenAsync(fileName);", statement);
            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }

        [TestCase("await ↓OpenAsync(fileName);")]
        [TestCase("await ↓OpenAsync(fileName).ConfigureAwait(false);")]
        public static void AwaitValueTaskOfStreamAsStatement(string statement)
        {
            var code = """
                namespace N
                {
                    using System.IO;
                    using System.Threading.Tasks;

                    public sealed class C
                    {
                        public async Task M(string fileName)
                        {
                            await ↓OpenAsync(fileName);
                        }

                        private static async ValueTask<Stream> OpenAsync(string fileName)
                        {
                            await Task.Delay(1);
                            return File.OpenRead(fileName);
                        }
                    }
                }
                """.AssertReplace("await ↓OpenAsync(fileName);", statement);
            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }

        [Test]
        public static void AwaitedValueTaskOfStreamLength()
        {
            var code = """
                namespace N
                {
                    using System.IO;
                    using System.Threading.Tasks;

                    public sealed class C
                    {
                        public async Task<long> M(string fileName)
                        {
                            return (await ↓OpenAsync(fileName)).Length;
                        }

                        private static async ValueTask<Stream> OpenAsync(string fileName)
                        {
                            await Task.Delay(1);
                            return File.OpenRead(fileName);
                        }
                    }
                }
                """;
            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }

        // Each call that returns its receiver passes on the value that the chain starts with, which is reported once.
        [TestCase("↓new Chained().Add(1).Add(2).Add(3);")]
        [TestCase("↓chained.Add(1).Create().Add(2).Add(3);")]
        public static void ChainOfCallsThatReturnTheReceiver(string statement)
        {
            var chained = @"
namespace N
{
    using System;

    public sealed class Chained : IDisposable
    {
        public Chained Add(int i)
        {
            return this;
        }

        public Chained Create() => new();

        public void Dispose()
        {
        }
    }
}";

            var code = @"
namespace N
{
    public static class C
    {
        public static void M(Chained chained)
        {
            ↓new Chained().Add(1).Add(2).Add(3);
        }
    }
}".AssertReplace("↓new Chained().Add(1).Add(2).Add(3);", statement);

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, chained, code);
        }
    }
}
