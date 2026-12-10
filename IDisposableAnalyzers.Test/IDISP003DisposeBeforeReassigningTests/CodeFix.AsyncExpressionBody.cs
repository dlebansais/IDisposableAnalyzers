namespace IDisposableAnalyzers.Test.IDISP003DisposeBeforeReassigningTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class CodeFix
{
    internal static class AsyncExpressionBody
    {
        [TestCase("async Task")]
        [TestCase("async ValueTask")]
        [TestCase("async void")]
        public static void Method(string modifiers)
        {
            var before = """
                namespace N;

                using System.IO;
                using System.Threading.Tasks;

                public sealed class C : System.IDisposable
                {
                    private Stream stream = File.OpenRead(string.Empty);

                    public async Task M() => ↓this.stream = await Task.FromResult<Stream>(File.OpenRead(string.Empty));

                    public void Dispose() => this.stream.Dispose();
                }
                """.AssertReplace("async Task M", $"{modifiers} M");

            var after = """
                namespace N;

                using System.IO;
                using System.Threading.Tasks;

                public sealed class C : System.IDisposable
                {
                    private Stream stream = File.OpenRead(string.Empty);

                    public async Task M()
                    {
                        this.stream?.Dispose();
                        this.stream = await Task.FromResult<Stream>(File.OpenRead(string.Empty));
                    }

                    public void Dispose() => this.stream.Dispose();
                }
                """.AssertReplace("async Task M", $"{modifiers} M");

            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
        }

        [TestCase("Task")]
        [TestCase("ValueTask")]
        public static void LocalFunction(string returnType)
        {
            var before = """
                namespace N;

                using System.IO;
                using System.Threading.Tasks;

                public sealed class C : System.IDisposable
                {
                    private Stream stream = File.OpenRead(string.Empty);

                    public Task M()
                    {
                        return L();

                        async Task L() => ↓this.stream = await Task.FromResult<Stream>(File.OpenRead(string.Empty));
                    }

                    public void Dispose() => this.stream.Dispose();
                }
                """.AssertReplace("Task M", $"{returnType} M")
                 .AssertReplace("async Task L", $"async {returnType} L");

            var after = """
                namespace N;

                using System.IO;
                using System.Threading.Tasks;

                public sealed class C : System.IDisposable
                {
                    private Stream stream = File.OpenRead(string.Empty);

                    public Task M()
                    {
                        return L();

                        async Task L()
                        {
                            this.stream?.Dispose();
                            this.stream = await Task.FromResult<Stream>(File.OpenRead(string.Empty));
                        }
                    }

                    public void Dispose() => this.stream.Dispose();
                }
                """.AssertReplace("Task M", $"{returnType} M")
                 .AssertReplace("async Task L", $"async {returnType} L");

            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
        }
    }
}
