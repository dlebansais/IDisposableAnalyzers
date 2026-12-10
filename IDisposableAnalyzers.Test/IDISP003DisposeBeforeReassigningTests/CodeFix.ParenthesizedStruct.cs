namespace IDisposableAnalyzers.Test.IDISP003DisposeBeforeReassigningTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class CodeFix
{
    internal static class ParenthesizedStruct
    {
        [TestCase("(this.s)")]
        [TestCase("(s)")]
        [TestCase("((this.s))")]
        public static void ParenthesizedStructFieldReassigned(string assigned)
        {
            var before = """
                namespace N
                {
                    using System;

                    public struct S : IDisposable
                    {
                        public void Dispose()
                        {
                        }
                    }

                    public sealed class C : IDisposable
                    {
                        private S s = new S();

                        public void M()
                        {
                            ↓(this.s) = new S();
                        }

                        public void Dispose() => this.s.Dispose();
                    }
                }
                """.AssertReplace("(this.s) = ", $"{assigned} = ");

            var after = """
                namespace N
                {
                    using System;

                    public struct S : IDisposable
                    {
                        public void Dispose()
                        {
                        }
                    }

                    public sealed class C : IDisposable
                    {
                        private S s = new S();

                        public void M()
                        {
                            (this.s).Dispose();
                            (this.s) = new S();
                        }

                        public void Dispose() => this.s.Dispose();
                    }
                }
                """.AssertReplace("(this.s).Dispose()", $"{assigned}.Dispose()")
                   .AssertReplace("(this.s) = ", $"{assigned} = ");

            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
        }
    }
}
