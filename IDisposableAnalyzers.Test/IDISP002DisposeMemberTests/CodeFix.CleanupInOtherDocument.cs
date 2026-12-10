namespace IDisposableAnalyzers.Test.IDISP002DisposeMemberTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class CodeFix
{
    internal static class CleanupInOtherDocument
    {
        private static readonly FieldAndPropertyDeclarationAnalyzer Analyzer = new();
        private static readonly DisposeMemberFix Fix = new();
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP002DisposeMember);

        [Test]
        public static void NoFixWhenTearDownIsInOtherDocument()
        {
            var part1 = """
                namespace N
                {
                    using System.IO;
                    using NUnit.Framework;

                    [TestFixture]
                    public partial class Tests
                    {
                        ↓private Stream? t;

                        [SetUp]
                        public void SetUp() => this.t = File.OpenRead(string.Empty);
                    }
                }
                """;

            var part2 = """
                namespace N
                {
                    using System;
                    using NUnit.Framework;

                    public partial class Tests
                    {
                        public void Unrelated1()
                        {
                            Console.WriteLine("Some long text that pushes the tear down method far away");
                        }

                        public void Unrelated2()
                        {
                            Console.WriteLine("Some long text that pushes the tear down method far away");
                        }

                        [TearDown]
                        public void TearDown()
                        {
                        }
                    }
                }
                """;

            RoslynAssert.NoFix(Analyzer, Fix, ExpectedDiagnostic, [part1, part2]);
        }

        [Test]
        public static void NoFixWhenTearDownIsAtTheStartOfOtherDocument()
        {
            var part1 = """
                namespace N
                {
                    using System.IO;
                    using NUnit.Framework;

                    [TestFixture]
                    public partial class Tests
                    {
                        ↓private Stream? t;

                        [SetUp]
                        public void SetUp() => this.t = File.OpenRead(string.Empty);
                    }
                }
                """;

            var part2 = """
                namespace N
                {
                    using NUnit.Framework;

                    public partial class Tests
                    {
                        [TearDown]
                        public void TearDown()
                        {
                        }
                    }
                }
                """;

            RoslynAssert.NoFix(Analyzer, Fix, ExpectedDiagnostic, [part1, part2]);
        }

        [Test]
        public static void NoFixForTupleFieldWhenDisposeIsInOtherDocument()
        {
            var part1 = """
                namespace N
                {
                    using System.IO;

                    public sealed partial class C
                    {
                        ↓private (Stream, Stream) pair;
                    }
                }
                """;

            var part2 = """
                namespace N
                {
                    using System;
                    using System.IO;

                    public sealed partial class C : IDisposable
                    {
                        public void Unrelated1()
                        {
                            Console.WriteLine("Some long text that pushes the interesting code far away");
                        }

                        public void Unrelated2()
                        {
                            Console.WriteLine("Some long text that pushes the interesting code far away");
                        }

                        public void M()
                        {
                            this.pair.Item1?.Dispose();
                            this.pair.Item1 = File.OpenRead(string.Empty);
                        }

                        public void Dispose()
                        {
                        }
                    }
                }
                """;

            RoslynAssert.NoFix(Analyzer, Fix, ExpectedDiagnostic, [part1, part2]);
        }
    }
}
