namespace IDisposableAnalyzers.Test.IDISP004DoNotIgnoreCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    // The flag tells that the caller keeps ownership, for a type declared in source as for a type of a library.
    internal static class OwnershipFlagOfSource
    {
        private const string Types = """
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

        private static readonly CreationAnalyzer Analyzer = new();
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP004DoNotIgnoreCreated);

        [TestCase("using var w = new W(↓new A(), leaveOpen: true);")]
        [TestCase("using var w = new W(↓new A(), flag);")]
        [TestCase("using var w = W.Create(↓new A(), leaveOpen: true);")]
        [TestCase("using var w = ↓new A().Wrap(leaveOpen: true);")]
        [TestCase("using var w = Ext.Wrap(↓new A(), leaveOpen: true);")]
        [TestCase("var w = new W(↓new A(), leaveOpen: true); w.Dispose();")]
        [TestCase("if (flag) { return new W(↓new A(), leaveOpen: true); }")]
        [TestCase("if (flag) { return W.Create(↓new A(), leaveOpen: true); }")]
        public static void InlineNotOwned(string statement)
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

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, Types, code);
        }

        [TestCase("public class C : B { public C() : base(↓new A(), leaveOpen: true) { } }")]
        [TestCase("public class C() : B(↓new A(), leaveOpen: true);")]
        public static void BaseConstructorNotOwned(string derived)
        {
            var code = """
                namespace N
                {
                    using System;

                    public class B : IDisposable
                    {
                        private readonly A inner;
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

                    DERIVED
                }
                """.AssertReplace("DERIVED", derived);

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, Types, code);
        }
    }
}
