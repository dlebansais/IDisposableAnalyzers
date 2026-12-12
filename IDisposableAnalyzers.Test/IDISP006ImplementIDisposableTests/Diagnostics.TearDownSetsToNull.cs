namespace IDisposableAnalyzers.Test.IDISP006ImplementIDisposableTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    internal static class TearDownSetsToNull
    {
        private static readonly FieldAndPropertyDeclarationAnalyzer Analyzer = new();
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP006ImplementIDisposable);

        [TestCase("private Disposable? disposable;", "this.disposable = new Disposable();", "this.disposable = null;", "")]
        [TestCase("private Disposable? disposable;", "this.disposable = new Disposable();", "this.disposable?.Dispose(); this.disposable = null;", "this.disposable = new Disposable();")]
        [TestCase("private Disposable? disposable = new();", "this.disposable = new Disposable();", "this.disposable?.Dispose(); this.disposable = null;", "")]
        [TestCase("private Disposable? disposable;", "this.Create(); } private void Create() { this.disposable = new Disposable();", "this.disposable?.Dispose();", "this.Create();")]
        public static void NotDisposedAfterEachAssignment(string field, string statements, string dispose, string test)
        {
            var code = """
                namespace N
                {
                    using System;
                    using NUnit.Framework;
        
                    public sealed class Disposable : IDisposable
                    {
                        public void Dispose()
                        {
                        }
                    }
        
                    public class Tests
                    {
                        ↓FIELD
        
                        [SetUp]
                        public void SetUp() { STATEMENTS }
        
                        [TearDown]
                        public void TearDown() { DISPOSE }
        
                        [Test]
                        public void Test() { TEST }
                    }
                }
                """
               .AssertReplace("FIELD", field)
               .AssertReplace("STATEMENTS", statements)
               .AssertReplace("DISPOSE", dispose)
               .AssertReplace("TEST", test);

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }
    }
}
