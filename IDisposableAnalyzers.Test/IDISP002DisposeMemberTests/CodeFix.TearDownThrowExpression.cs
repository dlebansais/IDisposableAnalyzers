namespace IDisposableAnalyzers.Test.IDISP002DisposeMemberTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class CodeFix
{
    internal static class TearDownThrowExpression
    {
        private static readonly FieldAndPropertyDeclarationAnalyzer Analyzer = new();
        private static readonly DisposeMemberFix Fix = new();
        private static readonly DisposeInTearDownFix TearDownFix = new();
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP002DisposeMember);

        private const string AsyncOnlyCode = """
            namespace N;

            using System;
            using System.Threading.Tasks;

            public sealed class AsyncOnly : IAsyncDisposable
            {
                public ValueTask DisposeAsync() => ValueTask.CompletedTask;
            }
            """;

        [TestCase("NUnit.Framework", "SetUp", "TearDown", "void")]
        [TestCase("NUnit.Framework", "SetUp", "TearDown", "System.Threading.Tasks.Task")]
        [TestCase("Microsoft.VisualStudio.TestTools.UnitTesting", "TestInitialize", "TestCleanup", "void")]
        public static void NoFixWhenCleanupIsThrowExpression(string framework, string initialize, string cleanup, string returnType)
        {
            var code = """
                namespace N;

                using System;
                using System.IO;
                using NUnit.Framework;

                public class Tests
                {
                    ↓private Stream? stream;

                    [SetUp]
                    public void Initialize()
                    {
                        this.stream = File.OpenRead(string.Empty);
                    }

                    [TearDown]
                    public void Cleanup() => throw new NotImplementedException();
                }
                """.AssertReplace("NUnit.Framework", framework)
                   .AssertReplace("[SetUp]", $"[{initialize}]")
                   .AssertReplace("[TearDown]", $"[{cleanup}]")
                   .AssertReplace("public void Cleanup()", $"public {returnType} Cleanup()");

            RoslynAssert.NoFix(Analyzer, Fix, ExpectedDiagnostic, code);
            RoslynAssert.NoFix(Analyzer, TearDownFix, ExpectedDiagnostic, code);
        }

        [Test]
        public static void NoFixForAsyncOnlyFieldWhenTearDownIsThrowExpression()
        {
            var code = """
                namespace N;

                using System;
                using NUnit.Framework;

                public class Tests
                {
                    ↓private AsyncOnly? f;

                    [SetUp]
                    public void SetUp()
                    {
                        this.f = new AsyncOnly();
                    }

                    [TearDown]
                    public void TearDown() => throw new NotImplementedException();
                }
                """;

            RoslynAssert.NoFix(Analyzer, Fix, ExpectedDiagnostic, [AsyncOnlyCode, code]);
            RoslynAssert.NoFix(Analyzer, TearDownFix, ExpectedDiagnostic, [AsyncOnlyCode, code]);
        }
    }
}
