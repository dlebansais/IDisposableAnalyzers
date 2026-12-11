namespace IDisposableAnalyzers.Test.IDISP003DisposeBeforeReassigningTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    private static readonly AssignmentAnalyzer Analyzer = new();
    private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP003DisposeBeforeReassigning);

    // The constructor or the initializer of the member runs before the object initializer, and the instance it creates is lost.
    [TestCase("public A? Prop { get; set; } = new A();", "new P { ↓Prop = new A() }")]
    [TestCase("public A? Prop = new A();", "new P { ↓Prop = new A() }")]
    [TestCase("public P() { this.Prop = new A(); } public A? Prop { get; set; }", "new P { ↓Prop = new A() }")]
    [TestCase("public P() => this.Init(); private void Init() => ↓this.Prop = new A(); public A? Prop { get; set; }", "new P { ↓Prop = new A() }")]
    [TestCase("public P Inner => this; public A? Prop { get; set; }", "new P { Inner = { ↓Prop = new A() } }")]
    public static void ObjectInitializerInTheSameType(string members, string expression)
    {
        var code = """
            namespace N
            {
                using System;

                public sealed class A : IDisposable
                {
                    public void Dispose()
                    {
                    }
                }

                public sealed class P : IDisposable
                {
                    MEMBERS

                    public static P Create() => EXPRESSION;

                    public void Dispose() => this.Prop?.Dispose();
                }
            }
            """.AssertReplace("MEMBERS", members).AssertReplace("EXPRESSION", expression);

        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
    }
}
