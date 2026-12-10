namespace IDisposableAnalyzers.Test.IDISP003DisposeBeforeReassigningTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class CodeFix
{
    internal static class LambdaExpressionBody
    {
        [TestCase("Func<Task> M() => async () =>")]
        [TestCase("Func<int, Task> M() => async x =>")]
        [TestCase("Func<Task> M() => static async () =>")]
        [TestCase("Func<ValueTask> M() => async () =>")]
        public static void AsyncReturnsNothing(string signature)
        {
            var before = """
                namespace N;

                using System;
                using System.IO;
                using System.Threading.Tasks;

                public sealed class C : IDisposable
                {
                    private static Stream stream = File.OpenRead(string.Empty);

                    public Func<Task> M() => async () => ↓stream = await Task.FromResult(File.OpenRead(string.Empty));

                    public void Dispose() => stream.Dispose();
                }
                """.AssertReplace("Func<Task> M() => async () =>", signature);

            var after = """
                namespace N;

                using System;
                using System.IO;
                using System.Threading.Tasks;

                public sealed class C : IDisposable
                {
                    private static Stream stream = File.OpenRead(string.Empty);

                    public Func<Task> M() => async () =>
                    {
                        stream?.Dispose();
                        stream = await Task.FromResult(File.OpenRead(string.Empty));
                    };

                    public void Dispose() => stream.Dispose();
                }
                """.AssertReplace("Func<Task> M() => async () =>", signature);

            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
        }

        [TestCase("Func<Stream> M() => () =>")]
        [TestCase("Func<int, Stream> M() => x =>")]
        [TestCase("Func<Task<Stream>> M() => async () =>")]
        public static void ReturnsValue(string signature)
        {
            var before = """
                namespace N;

                using System;
                using System.IO;
                using System.Threading.Tasks;

                public sealed class C : IDisposable
                {
                    private Stream? stream;

                    public Func<Stream> M() => () => ↓this.stream = File.OpenRead(string.Empty);

                    public void Dispose() => this.stream?.Dispose();
                }
                """.AssertReplace("Func<Stream> M() => () =>", signature);

            var after = """
                namespace N;

                using System;
                using System.IO;
                using System.Threading.Tasks;

                public sealed class C : IDisposable
                {
                    private Stream? stream;

                    public Func<Stream> M() => () =>
                    {
                        this.stream?.Dispose();
                        return this.stream = File.OpenRead(string.Empty);
                    };

                    public void Dispose() => this.stream?.Dispose();
                }
                """.AssertReplace("Func<Stream> M() => () =>", signature);

            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
        }

        [Test]
        public static void AsyncInstanceField()
        {
            var before = """
                namespace N
                {
                    using System;
                    using System.IO;
                    using System.Threading.Tasks;

                    public sealed class C : IDisposable
                    {
                        private Stream stream = File.OpenRead("a");

                        public Func<Task> Reset() => async () => ↓this.stream = await Task.FromResult(File.OpenRead("b"));

                        public void Dispose() => this.stream.Dispose();
                    }
                }
                """;

            var after = """
                namespace N
                {
                    using System;
                    using System.IO;
                    using System.Threading.Tasks;

                    public sealed class C : IDisposable
                    {
                        private Stream stream = File.OpenRead("a");

                        public Func<Task> Reset() => async () =>
                        {
                            this.stream?.Dispose();
                            this.stream = await Task.FromResult(File.OpenRead("b"));
                        };

                        public void Dispose() => this.stream.Dispose();
                    }
                }
                """;

            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
        }
    }
}
