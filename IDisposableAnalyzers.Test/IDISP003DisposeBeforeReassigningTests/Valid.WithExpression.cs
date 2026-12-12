namespace IDisposableAnalyzers.Test.IDISP003DisposeBeforeReassigningTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

// ReSharper disable once UnusedTypeParameter
internal static partial class Valid<T>
{
    // A with expression assigns the members of a copy: the original keeps the value that they had.
    [TestCase("public P Copy() => this with { Prop = new Disposable() };")]
    [TestCase("public P Copy() => this with { Field = new Disposable() };")]
    [TestCase("public P Copy() => this with { WithBody = new Disposable() };")]
    [TestCase("public P Copy() => this with { WithField = new Disposable() };")]
    [TestCase("public P Copy() => this with { Initialized = new Disposable() };")]
    [TestCase("public P Copy() { var p = this with { Prop = new Disposable() }; return p; }")]
    [TestCase("public static P Copy(P other) => other with { Prop = new Disposable() };")]
    [TestCase("public P Copy() => this with { Prop = new Disposable() }; public P Other() => this with { Prop = new Disposable() };")]
    [TestCase("public P Copy() => this with { Prop = new Disposable() }; public void Update() { this.Prop?.Dispose(); this.Prop = new Disposable(); }")]
    [TestCase("public P(int n) { this.Prop = new Disposable(); this.Copy = this with { Prop = new Disposable() }; } public P? Copy { get; }")]
    public static void WithExpressionInTheSameType(string member)
    {
        var code = """
            namespace N
            {
                using System;

                public sealed record P : IDisposable
                {
                    public Disposable? Field;
                    private Disposable? withBody;

                    public P()
                    {
                        this.Prop = new Disposable();
                    }

                    public Disposable? Prop { get; set; }

                    public Disposable? Initialized { get; set; } = new Disposable();

                    public Disposable? WithBody
                    {
                        get => this.withBody;
                        set => this.withBody = value;
                    }

                    public Disposable? WithField
                    {
                        get;
                        set => field = value;
                    }

                    public P Copy() => this;

                    public void Dispose()
                    {
                        this.Field?.Dispose();
                        this.withBody?.Dispose();
                        this.Prop?.Dispose();
                        this.Initialized?.Dispose();
                        this.WithField?.Dispose();
                    }
                }
            }
            """.AssertReplace("public P Copy() => this;", member);

        RoslynAssert.Valid(Analyzer, DisposableCode, code);
    }

    [TestCase("private P(P original) { }")]
    [TestCase("private P(P original) { this.Prop = null; }")]
    [TestCase("private P(P original) { this.Prop = original.Prop; }")]
    [TestCase("private P(P original) { this.Prop = original.Prop; this.Other = new Disposable(); }")]
    [TestCase("private P(P original) { this.Other = new Disposable(); }")]
    public static void WithExpressionWhenTheCopyConstructorDoesNotCreate(string constructor)
    {
        var code = """
            namespace N
            {
                using System;

                public sealed record P : IDisposable
                {
                    public P()
                    {
                    }

                    CONSTRUCTOR

                    public Disposable? Prop { get; set; } = new Disposable();

                    public Disposable? Other { get; set; }

                    public P Copy() => this with { Prop = new Disposable() };

                    public void Dispose()
                    {
                        this.Prop?.Dispose();
                        this.Other?.Dispose();
                    }
                }
            }
            """.AssertReplace("CONSTRUCTOR", constructor);

        RoslynAssert.Valid(Analyzer, DisposableCode, code);
    }

    [Test]
    public static void WithExpressionInAnotherType()
    {
        var code = """
            namespace N
            {
                using System;

                public sealed record P : IDisposable
                {
                    public Disposable? Prop { get; set; } = new Disposable();

                    public void Dispose() => this.Prop?.Dispose();
                }

                public struct S
                {
                    public S()
                    {
                        this.Prop = new Disposable();
                    }

                    public Disposable? Prop { get; set; }

                    public S Copy() => this with { Prop = new Disposable() };
                }

                public static class C
                {
                    public static P Copy(P p) => p with { Prop = new Disposable() };

                    public static S Copy(S s) => s with { Prop = new Disposable() };
                }
            }
            """;

        RoslynAssert.Valid(Analyzer, DisposableCode, code);
    }

    // A copy constructor does not run the initializers of the members.
    [TestCase("this.Prop = new Disposable();")]
    [TestCase("this.Field = new Disposable();")]
    [TestCase("this.Prop = null;")]
    [TestCase("this.Prop = original.Prop;")]
    public static void AssignedInCopyConstructor(string statement)
    {
        var code = """
            namespace N
            {
                using System;

                public sealed record P : IDisposable
                {
                    public Disposable? Field = new Disposable();

                    public P()
                    {
                    }

                    private P(P original)
                    {
                        this.Prop = null;
                    }

                    public Disposable? Prop { get; set; } = new Disposable();

                    public void Dispose()
                    {
                        this.Field?.Dispose();
                        this.Prop?.Dispose();
                    }
                }
            }
            """.AssertReplace("this.Prop = null;", statement);

        RoslynAssert.Valid(Analyzer, DisposableCode, code);
    }
}
