namespace IDisposableAnalyzers.Test.IDISP002DisposeMemberTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class CodeFix
{
    internal static class PartialTearDown
    {
        private static readonly FieldAndPropertyDeclarationAnalyzer Analyzer = new();
        private static readonly DisposeMemberFix Fix = new();
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP002DisposeMember);

        [Test]
        public static void FieldAssignedInSetUpWhenTearDownIsPartialMethodDefinition()
        {
            var before = """
                namespace N
                {
                    using System.IO;
                    using NUnit.Framework;

                    [TestFixture]
                    public partial class Tests
                    {
                        ↓private Stream? t;

                        [SetUp]
                        public void SetUp()
                        {
                            this.t = File.OpenRead(string.Empty);
                        }

                        [TearDown]
                        public partial void TearDown();
                    }

                    public partial class Tests
                    {
                        public partial void TearDown()
                        {
                        }
                    }
                }
                """;

            var after = """
                namespace N
                {
                    using System.IO;
                    using NUnit.Framework;

                    [TestFixture]
                    public partial class Tests
                    {
                        private Stream? t;

                        [SetUp]
                        public void SetUp()
                        {
                            this.t = File.OpenRead(string.Empty);
                        }

                        [TearDown]
                        public partial void TearDown();
                    }

                    public partial class Tests
                    {
                        public partial void TearDown()
                        {
                            this.t?.Dispose();
                        }
                    }
                }
                """;

            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
        }

        [Test]
        public static void NoFixForFieldAssignedInSetUpWhenTearDownIsAbstract()
        {
            var code = """
                namespace N
                {
                    using System.IO;
                    using NUnit.Framework;

                    [TestFixture]
                    public abstract class Tests
                    {
                        ↓private Stream? t;

                        [SetUp]
                        public void SetUp()
                        {
                            this.t = File.OpenRead(string.Empty);
                        }

                        [TearDown]
                        public abstract void TearDown();
                    }
                }
                """;

            RoslynAssert.NoFix(Analyzer, Fix, ExpectedDiagnostic, code);
        }
    }
}
