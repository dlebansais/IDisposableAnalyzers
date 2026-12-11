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
}
