namespace IDisposableAnalyzers.Test.IDISP003DisposeBeforeReassigningTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    // The copy constructor runs before the with initializer, and the instance it creates is lost.
    [TestCase("private P(P original) { this.Prop = new A(); }", "public P Copy() => this with { ↓Prop = new A() };")]
    [TestCase("private P(P original) => this.Prop = new A();", "public P Copy() => this with { ↓Prop = new A() };")]
    [TestCase("private P(P original) { this.Prop = new A(); }", "public static P Copy(P other) => other with { ↓Prop = new A() };")]
    [TestCase("private P(P original) { this.Prop = new A(); }", "public P(int n) { this.Copy = this with { ↓Prop = new A() }; } public P? Copy { get; }")]
    public static void WithExpressionWhenTheCopyConstructorCreates(string constructor, string member)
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

                public sealed record P : IDisposable
                {
                    public P()
                    {
                    }

                    CONSTRUCTOR

                    public A? Prop { get; set; }

                    MEMBER

                    public void Dispose() => this.Prop?.Dispose();
                }
            }
            """.AssertReplace("CONSTRUCTOR", constructor).AssertReplace("MEMBER", member);

        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
    }

    [Test]
    public static void WithExpressionWhenTheCopyConstructorOfTheBaseRecordCreates()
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

                public record B : IDisposable
                {
                    public B()
                    {
                    }

                    protected B(B original)
                    {
                        this.Prop = new A();
                    }

                    public A? Prop { get; set; }

                    public virtual void Dispose() => this.Prop?.Dispose();
                }

                public record P : B
                {
                    public P Copy() => this with { ↓Prop = new A() };
                }
            }
            """;

        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
    }

    [Test]
    public static void WithExpressionInAnotherTypeWhenTheCopyConstructorCreates()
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

                public sealed record P : IDisposable
                {
                    public P()
                    {
                    }

                    private P(P original)
                    {
                        this.Prop = new A();
                    }

                    public A? Prop { get; set; }

                    public void Dispose() => this.Prop?.Dispose();
                }

                public static class C
                {
                    public static P Copy(P p) => p with { ↓Prop = new A() };
                }
            }
            """;

        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
    }

    [Test]
    public static void AssignedTwiceInCopyConstructor()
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

                public sealed record P : IDisposable
                {
                    public P()
                    {
                    }

                    private P(P original)
                    {
                        this.Prop = new A();
                        ↓this.Prop = new A();
                    }

                    public A? Prop { get; set; } = new A();

                    public void Dispose() => this.Prop?.Dispose();
                }
            }
            """;

        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
    }

    [TestCase("set")]
    [TestCase("init")]
    public static void WithExpressionWhenTheCopyConstructorCreatesTheBackingField(string accessor)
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

                public sealed record P : IDisposable
                {
                    private A? a;

                    public P()
                    {
                    }

                    private P(P original)
                    {
                        this.a = new A();
                    }

                    public A? Prop
                    {
                        get => this.a;
                        set => this.a = value;
                    }

                    public P Copy() => this with { ↓Prop = new A() };

                    public void Dispose() => this.a?.Dispose();
                }
            }
            """.AssertReplace("set =>", accessor + " =>");

        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
    }
}
