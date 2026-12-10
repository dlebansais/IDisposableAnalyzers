namespace IDisposableAnalyzers.Test.IDISP003DisposeBeforeReassigningTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class CodeFix
{
    internal static class ExplicitStructDisposable
    {
        [Test]
        public static void LocalReassigned()
        {
            var before = """
                namespace N
                {
                    using System;

                    public struct S : IDisposable
                    {
                        void IDisposable.Dispose()
                        {
                        }
                    }

                    public static class C
                    {
                        public static void M()
                        {
                            var s = new S();
                            ↓s = new S();
                            ((IDisposable)s).Dispose();
                        }
                    }
                }
                """;

            var after = """
                namespace N
                {
                    using System;

                    public struct S : IDisposable
                    {
                        void IDisposable.Dispose()
                        {
                        }
                    }

                    public static class C
                    {
                        public static void M()
                        {
                            var s = new S();
                            ((IDisposable)s).Dispose();
                            s = new S();
                            ((IDisposable)s).Dispose();
                        }
                    }
                }
                """;

            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
        }
    }
}
