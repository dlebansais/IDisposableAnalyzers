namespace IDisposableAnalyzers.Test.IDISP002DisposeMemberTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid
{
    // NUnit calls OneTimeTearDown, then Dispose: either can dispose the member.
    [TestCase("private readonly Disposable disposable = new();", "this.disposable.Dispose()")]
    [TestCase("private readonly (Disposable, int) disposable = (new Disposable(), 1);", "this.disposable.Item1.Dispose()")]
    public static void InitializedAndDisposedInOneTimeTearDownOfDisposableFixture(string member, string expression)
    {
        var code = """
            namespace N
            {
                using System;
                using NUnit.Framework;

                public sealed class Tests : IDisposable
                {
                    MEMBER

                    [OneTimeTearDown]
                    public void Delete() => EXPRESSION;

                    public void Dispose()
                    {
                    }
                }
            }
            """.AssertReplace("MEMBER", member).AssertReplace("EXPRESSION", expression);

        RoslynAssert.Valid(Analyzer, DisposableCode, code);
    }
}
