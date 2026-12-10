namespace IDisposableAnalyzers.Test.IDISP003DisposeBeforeReassigningTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class CodeFix
{
    internal static class TupleElementAssigned
    {
        [TestCase("this.pair.Item1")]
        [TestCase("pair.Item1")]
        public static void MemberElementAssignedInPublicMethod(string element)
        {
            var before = """
                namespace N
                {
                    using System.IO;

                    public class C
                    {
                        private (Stream?, int) pair;

                        public void M(string file)
                        {
                            ↓this.pair.Item1 = File.OpenRead(file);
                        }
                    }
                }
                """.AssertReplace("this.pair.Item1", element);

            var after = """
                namespace N
                {
                    using System.IO;

                    public class C
                    {
                        private (Stream?, int) pair;

                        public void M(string file)
                        {
                            this.pair.Item1?.Dispose();
                            this.pair.Item1 = File.OpenRead(file);
                        }
                    }
                }
                """.AssertReplace("this.pair.Item1", element);

            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
        }

        [Test]
        public static void NamedMemberElementAssignedInPublicMethodExpressionBody()
        {
            var before = """
                namespace N
                {
                    using System.IO;

                    public class C
                    {
                        private (Stream? Reader, int Count) pair;

                        public void M(string file) => ↓this.pair.Reader = File.OpenRead(file);
                    }
                }
                """;

            var after = """
                namespace N
                {
                    using System.IO;

                    public class C
                    {
                        private (Stream? Reader, int Count) pair;

                        public void M(string file)
                        {
                            this.pair.Reader?.Dispose();
                            this.pair.Reader = File.OpenRead(file);
                        }
                    }
                }
                """;

            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
        }

        [Test]
        public static void MemberElementAssignedInTwoMethods()
        {
            var before = """
                namespace N
                {
                    using System;
                    using System.IO;

                    public sealed class C : IDisposable
                    {
                        private (Stream?, int) pair;

                        public void M1(string file)
                        {
                            ↓this.pair.Item1 = File.OpenRead(file);
                        }

                        public void M2(string file)
                        {
                            this.pair.Item1?.Dispose();
                            this.pair.Item1 = File.OpenRead(file);
                        }

                        public void Dispose()
                        {
                            this.pair.Item1?.Dispose();
                        }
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
                        private (Stream?, int) pair;

                        public void M1(string file)
                        {
                            this.pair.Item1?.Dispose();
                            this.pair.Item1 = File.OpenRead(file);
                        }

                        public void M2(string file)
                        {
                            this.pair.Item1?.Dispose();
                            this.pair.Item1 = File.OpenRead(file);
                        }

                        public void Dispose()
                        {
                            this.pair.Item1?.Dispose();
                        }
                    }
                }
                """;

            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
        }
    }
}
