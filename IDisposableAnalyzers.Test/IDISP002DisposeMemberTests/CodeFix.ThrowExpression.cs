namespace IDisposableAnalyzers.Test.IDISP002DisposeMemberTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class CodeFix
{
    internal static class ThrowExpression
    {
        private static readonly FieldAndPropertyDeclarationAnalyzer Analyzer = new();
        private static readonly DisposeMemberFix Fix = new();
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP002DisposeMember);

        [TestCase("throw new NotImplementedException()")]
        [TestCase("throw new InvalidOperationException(\"Not supported.\")")]
        public static void NoFixForFieldInDisposeThrowingExpression(string expression)
        {
            var code = """
                namespace N;

                using System;
                using System.IO;

                public sealed class C : IDisposable
                {
                    ↓private readonly MemoryStream b = new MemoryStream();

                    public void Dispose() => throw new NotImplementedException();
                }
                """.AssertReplace("throw new NotImplementedException()", expression);

            RoslynAssert.NoFix(Analyzer, Fix, ExpectedDiagnostic, code);
        }

        [Test]
        public static void NoFixForFieldInTearDownThrowingExpression()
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
                    public void TearDown() => throw new NotImplementedException();
                }
                """;

            RoslynAssert.NoFix(Analyzer, Fix, ExpectedDiagnostic, code);
        }
    }
}
