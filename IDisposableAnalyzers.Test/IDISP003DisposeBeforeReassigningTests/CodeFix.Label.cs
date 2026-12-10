namespace IDisposableAnalyzers.Test.IDISP003DisposeBeforeReassigningTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class CodeFix
{
    internal static class Label
    {
        private static readonly ArgumentAnalyzer ArgumentAnalyzer = new();

        [TestCase("again:", "if (this.stream.Length == 0) goto again;")]
        [TestCase("first: again:", "if (this.stream.Length == 0) goto again; else goto first;")]
        public static void InterlockedExchangeUnderLabel(string labels, string jump)
        {
            var before = """
                namespace N;

                using System.IO;
                using System.Threading;

                public sealed class C : System.IDisposable
                {
                    private Stream? stream = File.OpenRead(string.Empty);

                    public void M()
                    {
                        again:
                        Interlocked.Exchange(↓ref this.stream, File.OpenRead(string.Empty));
                        if (this.stream.Length == 0) goto again;
                    }

                    public void Dispose() => this.stream?.Dispose();
                }
                """.AssertReplace("again:", labels)
                 .AssertReplace("if (this.stream.Length == 0) goto again;", jump);

            var after = """
                namespace N;

                using System.IO;
                using System.Threading;

                public sealed class C : System.IDisposable
                {
                    private Stream? stream = File.OpenRead(string.Empty);

                    public void M()
                    {
                        again:
                        this.stream?.Dispose();
                        Interlocked.Exchange(ref this.stream, File.OpenRead(string.Empty));
                        if (this.stream.Length == 0) goto again;
                    }

                    public void Dispose() => this.stream?.Dispose();
                }
                """.AssertReplace("again:", labels)
                 .AssertReplace("if (this.stream.Length == 0) goto again;", jump);

            RoslynAssert.CodeFix(ArgumentAnalyzer, Fix, ExpectedDiagnostic, before, after);
        }

        [Test]
        public static void AssignmentUnderLabelInSwitchSection()
        {
            var before = """
                namespace N;

                using System.IO;

                public sealed class C : System.IDisposable
                {
                    private Stream? stream = File.OpenRead(string.Empty);

                    public void M(int i)
                    {
                        switch (i)
                        {
                            case 0:
                                again:
                                ↓this.stream = File.OpenRead(string.Empty);
                                if (this.stream.Length == 0) goto again;
                                break;
                        }
                    }

                    public void Dispose() => this.stream?.Dispose();
                }
                """;

            var after = """
                namespace N;

                using System.IO;

                public sealed class C : System.IDisposable
                {
                    private Stream? stream = File.OpenRead(string.Empty);

                    public void M(int i)
                    {
                        switch (i)
                        {
                            case 0:
                                again:
                                this.stream?.Dispose();
                                this.stream = File.OpenRead(string.Empty);
                                if (this.stream.Length == 0) goto again;
                                break;
                        }
                    }

                    public void Dispose() => this.stream?.Dispose();
                }
                """;

            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
        }
    }
}
