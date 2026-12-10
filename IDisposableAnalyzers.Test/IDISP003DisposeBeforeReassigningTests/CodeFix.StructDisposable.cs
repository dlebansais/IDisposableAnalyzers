namespace IDisposableAnalyzers.Test.IDISP003DisposeBeforeReassigningTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class CodeFix
{
    internal static class StructDisposable
    {
        [TestCase("var t = (new S(), 1);", "t.Item1")]
        [TestCase("var t = (Value: new S(), Count: 1);", "t.Value")]
        [TestCase("var t = new S();", "t")]
        public static void StructReassigned(string declaration, string disposable)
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

                    public static class C
                    {
                        public static void M()
                        {
                            var t = (new S(), 1);
                            ↓t.Item1 = new S();
                            t.Item1.Dispose();
                        }
                    }
                }
                """.AssertReplace("var t = (new S(), 1);", declaration)
                   .AssertReplace("t.Item1", disposable);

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

                    public static class C
                    {
                        public static void M()
                        {
                            var t = (new S(), 1);
                            t.Item1.Dispose();
                            t.Item1 = new S();
                            t.Item1.Dispose();
                        }
                    }
                }
                """.AssertReplace("var t = (new S(), 1);", declaration)
                   .AssertReplace("t.Item1", disposable);

            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
        }
    }
}
