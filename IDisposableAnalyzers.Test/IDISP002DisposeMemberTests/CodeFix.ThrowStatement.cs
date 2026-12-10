namespace IDisposableAnalyzers.Test.IDISP002DisposeMemberTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class CodeFix
{
    internal static class ThrowStatement
    {
        private static readonly FieldAndPropertyDeclarationAnalyzer Analyzer = new();
        private static readonly DisposeMemberFix Fix = new();
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP002DisposeMember);

        [TestCase("throw new NotImplementedException();")]
        [TestCase("throw new InvalidOperationException(\"Not supported.\");")]
        public static void NoFixForFieldInDisposeEndingWithThrow(string statement)
        {
            var code = """
                namespace N;

                using System;
                using System.IO;

                public sealed class C : IDisposable
                {
                    ↓private readonly MemoryStream b = new MemoryStream();

                    public void Dispose()
                    {
                        throw new NotImplementedException();
                    }
                }
                """.AssertReplace("throw new NotImplementedException();", statement);

            RoslynAssert.NoFix(Analyzer, Fix, ExpectedDiagnostic, code);
        }

        [Test]
        public static void NoFixForFieldInDisposeAsyncEndingWithThrow()
        {
            var code = """
                namespace N;

                using System;
                using System.IO;
                using System.Threading.Tasks;

                public sealed class C : IAsyncDisposable
                {
                    ↓private readonly MemoryStream b = new MemoryStream();

                    public ValueTask DisposeAsync()
                    {
                        throw new NotImplementedException();
                    }
                }
                """;

            RoslynAssert.NoFix(Analyzer, Fix, ExpectedDiagnostic, code);
        }

        [Test]
        public static void NoFixForFieldInVirtualDisposeEndingWithThrow()
        {
            var code = """
                namespace N;

                using System;
                using System.IO;

                public class C : IDisposable
                {
                    ↓private readonly MemoryStream b = new MemoryStream();

                    public void Dispose()
                    {
                        this.Dispose(true);
                    }

                    protected virtual void Dispose(bool disposing)
                    {
                        throw new NotImplementedException();
                    }
                }
                """;

            RoslynAssert.NoFix(Analyzer, Fix, ExpectedDiagnostic, code);
        }

        [Test]
        public static void NoFixForFieldInTearDownEndingWithThrow()
        {
            var code = """
                namespace N;

                using System;
                using System.IO;
                using NUnit.Framework;

                [TestFixture]
                public class Tests
                {
                    ↓private Stream? t;

                    [SetUp]
                    public void SetUp()
                    {
                        this.t = File.OpenRead(string.Empty);
                    }

                    [TearDown]
                    public void TearDown()
                    {
                        throw new NotImplementedException();
                    }
                }
                """;

            RoslynAssert.NoFix(Analyzer, Fix, ExpectedDiagnostic, code);
        }
    }
}
