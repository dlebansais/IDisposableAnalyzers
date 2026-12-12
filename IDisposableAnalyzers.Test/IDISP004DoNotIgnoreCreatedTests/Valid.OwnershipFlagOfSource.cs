namespace IDisposableAnalyzers.Test.IDISP004DoNotIgnoreCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid
{
    private const string FlagTypes = """
        namespace N
        {
            using System;

            public sealed class A : IDisposable
            {
                public void Dispose()
                {
                }
            }

            public sealed class W : IDisposable
            {
                private readonly A inner;
                private readonly bool leaveOpen;

                public W(A inner, bool leaveOpen = false)
                {
                    this.inner = inner;
                    this.leaveOpen = leaveOpen;
                }

                public static W Create(A inner, bool leaveOpen) => new W(inner, leaveOpen);

                public void Dispose()
                {
                    if (!this.leaveOpen)
                    {
                        this.inner.Dispose();
                    }
                }
            }

            public sealed class P : IDisposable
            {
                private readonly bool leaveOpen;

                public P(A inner, bool leaveOpen = false)
                {
                    this.Inner = inner;
                    this.leaveOpen = leaveOpen;
                }

                public A Inner { get; }

                public void Dispose()
                {
                    if (!this.leaveOpen)
                    {
                        this.Inner.Dispose();
                    }
                }
            }

            public static class Ext
            {
                public static W Wrap(this A inner, bool leaveOpen) => new W(inner, leaveOpen);

                public static A Same(A inner, bool leaveOpen) => leaveOpen ? inner : inner;

                public static void Use(A inner, bool leaveOpen)
                {
                    if (!leaveOpen)
                    {
                        inner.Dispose();
                    }
                }
            }
        }
        """;

    [TestCase("using var w = new W(new A());")]
    [TestCase("using var w = new W(new A(), leaveOpen: false);")]
    [TestCase("using var w = W.Create(new A(), leaveOpen: false);")]
    [TestCase("using var w = new A().Wrap(leaveOpen: false);")]
    [TestCase("Ext.Use(new A(), leaveOpen: false);")]
    public static void OwnedThroughFlagOfSource(string statement)
    {
        var code = """
            namespace N
            {
                public static class C
                {
                    public static object? M(bool flag)
                    {
                        STATEMENT
                        return null;
                    }
                }
            }
            """.AssertReplace("STATEMENT", statement);

        RoslynAssert.Valid(Analyzer, FlagTypes, code);
    }

    // The caller keeps ownership, and has access to the value.
    [TestCase("var p = new P(new A(), leaveOpen: true); p.Inner.Dispose(); p.Dispose();")]
    [TestCase("using var a = Ext.Same(new A(), leaveOpen: true);")]
    public static void AccessibleWhenNotOwnedThroughFlagOfSource(string statement)
    {
        var code = """
            namespace N
            {
                public static class C
                {
                    public static object? M(bool flag)
                    {
                        STATEMENT
                        return null;
                    }
                }
            }
            """.AssertReplace("STATEMENT", statement);

        RoslynAssert.Valid(Analyzer, FlagTypes, code);
    }

    [Test]
    public static void BaseConstructorNotOwnedButDisposedByDerived()
    {
        var code = """
            namespace N
            {
                using System;
                public class B : IDisposable
                {
                    protected readonly A inner;
                    private readonly bool leaveOpen;
                    public B(A inner, bool leaveOpen)
                    {
                        this.inner = inner;
                        this.leaveOpen = leaveOpen;
                    }
                    public virtual void Dispose()
                    {
                        if (!this.leaveOpen)
                        {
                            this.inner.Dispose();
                        }
                    }
                }

                public class C : B
                {
                    public C()
                        : base(new A(), leaveOpen: true)
                    {
                    }

                    public override void Dispose()
                    {
                        this.inner.Dispose();
                        base.Dispose();
                    }
                }
            }
            """;

        RoslynAssert.Valid(Analyzer, FlagTypes, code);
    }
}
