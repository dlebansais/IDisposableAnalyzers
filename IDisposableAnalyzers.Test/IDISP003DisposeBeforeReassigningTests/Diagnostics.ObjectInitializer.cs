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

    // The setter replaces the value that the initializer of the field or the constructor created.
    [TestCase("private A? a = new A(); public A? Prop { get => this.a; set => this.a = value; }", "new P { ↓Prop = new A() }")]
    [TestCase("private A? a = new A(); public A? Prop { get => this.a; set { this.a = value; } }", "new P { ↓Prop = new A() }")]
    [TestCase("private A? a = new A(); public A? Prop { get => this.a; init => this.a = value; }", "new P { ↓Prop = new A() }")]
    [TestCase("public A? Prop { get; set { field = value; } } = new A();", "new P { ↓Prop = new A() }")]
    [TestCase("private A? a; public P() { this.a = new A(); } public A? Prop { get => this.a; set { this.a = value; } }", "new P { ↓Prop = new A() }")]
    [TestCase("private A? a; public P() : this(1) { } public P(int n) { this.a = new A(); } public A? Prop { get => this.a; set { this.a = value; } }", "new P { ↓Prop = new A() }")]
    [TestCase("public P() { } public P(int n) { this.Prop = new A(); } public A? Prop { get; set; }", "new P(1) { ↓Prop = new A() }")]
    [TestCase("public P(A? a) { this.Prop = a; } public A? Prop { get; set; }", "new P(new A()) { ↓Prop = new A() }")]
    public static void ObjectInitializerWhenTheNewInstanceHasCreated(string members, string expression)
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

        var typeCode = code.AssertReplace("public static P Create() => " + expression + ";", string.Empty);
        var otherCode = """
            namespace N
            {
                public static class C
                {
                    public static P Create() => EXPRESSION;
                }
            }
            """.AssertReplace("EXPRESSION", expression);

        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, typeCode, otherCode);
    }

    [TestCase("public class P : B { }", "new P { ↓Prop = new A() }")]
    [TestCase("public class P : B { public P() { } }", "new P { ↓Prop = new A() }")]
    [TestCase("public class P : B { public P() : base(1) { } }", "new P { ↓Prop = new A() }")]
    [TestCase("public class P() : B(1) { }", "new P { ↓Prop = new A() }")]
    [TestCase("public class P : B { public P() : base(false) { this.Prop = new A(); } }", "new P { ↓Prop = new A() }")]
    public static void ObjectInitializerWhenTheConstructorOfTheBaseTypeCreates(string type, string expression)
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

                public class B : IDisposable
                {
                    public B()
                    {
                        this.Prop = new A();
                    }

                    public B(int n)
                        : this()
                    {
                    }

                    public B(bool flag)
                    {
                    }

                    public A? Prop { get; set; }

                    public virtual void Dispose() => this.Prop?.Dispose();
                }

                TYPE

                public static class C
                {
                    public static P Create() => EXPRESSION;
                }
            }
            """.AssertReplace("TYPE", type).AssertReplace("EXPRESSION", expression);

        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
    }
}
