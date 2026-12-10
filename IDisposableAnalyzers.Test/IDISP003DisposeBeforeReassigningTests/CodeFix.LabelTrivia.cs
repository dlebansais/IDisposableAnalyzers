namespace IDisposableAnalyzers.Test.IDISP003DisposeBeforeReassigningTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class CodeFix
{
    internal static class LabelTrivia
    {
        [Test]
        public static void CommentsStayOnTheStatementUnderLabel()
        {
            var before = """
                namespace N
                {
                    using System;
                    using System.IO;

                    public sealed class C : IDisposable
                    {
                        private Stream? stream;

                        public void M()
                        {
                            again:
                            // reopen
                            ↓this.stream = File.OpenRead("b"); // open
                            if (this.stream.Length == 0)
                            {
                                goto again;
                            }
                        }

                        public void Dispose() => this.stream?.Dispose();
                    }
                }
                """;

            var after = """
                namespace N
                {
                    using System;
                    using System.IO;

                    public sealed class C : IDisposable
                    {
                        private Stream? stream;

                        public void M()
                        {
                            again:
                            this.stream?.Dispose();
                            // reopen
                            this.stream = File.OpenRead("b"); // open
                            if (this.stream.Length == 0)
                            {
                                goto again;
                            }
                        }

                        public void Dispose() => this.stream?.Dispose();
                    }
                }
                """;

            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
        }
    }
}
