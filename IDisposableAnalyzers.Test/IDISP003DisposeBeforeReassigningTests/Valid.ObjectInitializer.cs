namespace IDisposableAnalyzers.Test.IDISP003DisposeBeforeReassigningTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

// ReSharper disable once UnusedTypeParameter
internal static partial class Valid<T>
{
    // An object initializer assigns the members of a new instance: what other code assigns to them belongs to other instances.
    [TestCase("public static P Create() => new P { Prop = new Disposable() };")]
    [TestCase("public static P Create() => new() { Prop = new Disposable() };")]
    [TestCase("public static P Create() => new P { Field = new Disposable() };")]
    [TestCase("public static P Create() => new P { WithBody = new Disposable() };")]
    [TestCase("public static P Create() => new P { WithField = new Disposable() };")]
    [TestCase("public static P Create() => new P(1) { Prop = new Disposable() };")]
    [TestCase("public P Create() { var p = new P { Prop = new Disposable() }; return p; }")]
    [TestCase("public static P Create() => new P { Prop = new Disposable() }; public static P Other() => new P { Prop = new Disposable() };")]
    [TestCase("public static P Create() => new P { Prop = new Disposable() }; public void Update() { this.Prop?.Dispose(); this.Prop = new Disposable(); }")]
    public static void ObjectInitializerInTheSameType(string member)
    {
        var code = """
            namespace N
            {
                using System;

                public sealed class P : IDisposable
                {
                    public Disposable? Field;
                    private Disposable? withBody;

                    public P()
                    {
                    }

                    public P(int n)
                    {
                        this.N = n;
                    }

                    public int N { get; }

                    public Disposable? Prop { get; set; }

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

                    public static P Create() => new P();

                    public void Dispose()
                    {
                        this.Field?.Dispose();
                        this.withBody?.Dispose();
                        this.Prop?.Dispose();
                        this.WithField?.Dispose();
                    }
                }
            }
            """.AssertReplace("public static P Create() => new P();", member);

        RoslynAssert.Valid(Analyzer, DisposableCode, code);
    }

    // Only the constructor that is called has assigned the member of the new instance.
    [TestCase("public P() { } public P(int n) { this.Prop = new Disposable(); } public Disposable? Prop { get; set; }", "new P { Prop = new Disposable() }")]
    [TestCase("private Disposable? a; public P() { } public P(int n) { this.a = new Disposable(); } public Disposable? Prop { get => this.a; set { this.a = value; } }", "new P { Prop = new Disposable() }")]
    [TestCase("private Disposable? a; public P() { } public P(Disposable? a) { this.a = a; } public Disposable? Prop { get => this.a; set { this.a = value; } }", "new P(other) { Prop = new Disposable() }")]
    [TestCase("private Disposable? a = new Disposable(); public Disposable? Prop { get => this.a; set { this.a?.Dispose(); this.a = value; } }", "new P { Prop = new Disposable() }")]
    [TestCase("private Disposable? a = new Disposable(); public Disposable? Prop { get => this.a; init { this.a?.Dispose(); this.a = value; } }", "new P { Prop = new Disposable() }")]
    [TestCase("private Disposable? a; public Disposable? Prop { get => this.a ??= new Disposable(); set { this.a = value; } }", "new P { Prop = new Disposable() }")]
    public static void ObjectInitializerWhenTheNewInstanceHasNotCreated(string members, string expression)
    {
        var code = """
            namespace N
            {
                using System;

                public sealed class P : IDisposable
                {
                    MEMBERS

                    public static P Create(Disposable? other) => EXPRESSION;

                    public void Dispose() => this.Prop?.Dispose();
                }
            }
            """.AssertReplace("MEMBERS", members).AssertReplace("EXPRESSION", expression);

        RoslynAssert.Valid(Analyzer, DisposableCode, code);
    }

    [Test]
    public static void ObjectInitializerInTheConstructor()
    {
        var code = """
            namespace N
            {
                using System;

                public sealed class P : IDisposable
                {
                    private readonly P? child;

                    public P()
                    {
                    }

                    public P(int n)
                    {
                        this.Prop = new Disposable();
                        this.child = new P { Prop = new Disposable() };
                    }

                    public Disposable? Prop { get; set; }

                    public void Dispose()
                    {
                        this.Prop?.Dispose();
                        this.child?.Dispose();
                    }
                }
            }
            """;

        RoslynAssert.Valid(Analyzer, DisposableCode, code);
    }

    // The setter may have received the previous value, which the type does not own.
    [Test]
    public static void SetterOfThisWhenTheFieldIsInitialized()
    {
        var code = """
            namespace N
            {
                using System;

                public sealed class P : IDisposable
                {
                    private Disposable? a = new Disposable();

                    public Disposable? Prop
                    {
                        get => this.a;
                        set => this.a = value;
                    }

                    public void Update() => this.Prop = new Disposable();

                    public void Dispose() => this.a?.Dispose();
                }
            }
            """;

        RoslynAssert.Valid(Analyzer, DisposableCode, code);
    }
}
