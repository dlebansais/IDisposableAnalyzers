namespace IDisposableAnalyzers.Test.IDISP010CallBaseDisposeTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class CodeFix
{
    [Test]
    public static void NoFixWhenDisposeBoolBodyEndsWithThrow()
    {
        var before = """
            namespace N;

            using System;
            using System.ComponentModel;

            public class C : Component
            {
                protected override void ↓Dispose(bool disposing)
                {
                    throw new NotSupportedException();
                }
            }
            """;

        RoslynAssert.NoFix(Analyzer, Fix, ExpectedDiagnostic, before);
    }

    [Test]
    public static void NoFixWhenDisposeBodyEndsWithThrow()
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

            using System;

            public class C : BaseClass
            {
                public override void ↓Dispose()
                {
                    throw new NotSupportedException();
                }
            }
            """;

        RoslynAssert.NoFix(Analyzer, Fix, ExpectedDiagnostic, new[] { baseClass, before });
    }
}
