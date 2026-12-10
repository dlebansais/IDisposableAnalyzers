namespace IDisposableAnalyzers.Test.IDISP010CallBaseDisposeTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class CodeFix
{
    internal static class ExpressionBody
    {
        private static readonly DisposeMethodAnalyzer Analyzer = new();
        private static readonly AddBaseCallFix Fix = new();
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP010CallBaseDispose);

        [Test]
        public static void DisposeBoolOverride()
        {
            var before = """
                namespace N;

                using System.ComponentModel;

                public class C : Component
                {
                    protected override void ↓Dispose(bool disposing) => this.Release();

                    private void Release()
                    {
                    }
                }
                """;

            var after = """
                namespace N;

                using System.ComponentModel;

                public class C : Component
                {
                    protected override void Dispose(bool disposing)
                    {
                        this.Release();
                        base.Dispose(disposing);
                    }

                    private void Release()
                    {
                    }
                }
                """;

            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
        }

        [Test]
        public static void DisposeOverride()
        {
            var baseClass = """
                namespace N;

                using System;

                public abstract class BaseClass : IDisposable
                {
                    private readonly IDisposable disposable = new System.IO.MemoryStream();

                    public virtual void Dispose()
                    {
                        this.disposable.Dispose();
                        GC.SuppressFinalize(this);
                    }
                }
                """;

            var before = """
                namespace N;

                public class C : BaseClass
                {
                    public override void ↓Dispose() => this.Release();

                    private void Release()
                    {
                    }
                }
                """;

            var after = """
                namespace N;

                public class C : BaseClass
                {
                    public override void Dispose()
                    {
                        this.Release();
                        base.Dispose();
                    }

                    private void Release()
                    {
                    }
                }
                """;

            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, new[] { baseClass, before }, after);
        }
    }
}
