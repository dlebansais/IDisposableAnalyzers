namespace IDisposableAnalyzers.Test.IDISP017PreferUsingTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class CodeFix
{
    private const string RefStructPattern = """
        namespace N;

        public ref struct P
        {
            public void Dispose()
            {
            }
        }
        """;

    private const string RefStructDisposable = """
        namespace N;

        using System;

        public ref struct R : IDisposable
        {
            public void Dispose()
            {
            }
        }
        """;

    [Test]
    public static void LockEnterScopeLocal()
    {
        var before = """
            namespace N;

            using System.Threading;

            public sealed class C
            {
                private readonly Lock gate = new();
                private int count;

                public void M()
                {
                    var scope = this.gate.EnterScope();
                    this.count++;
                    ↓scope.Dispose();
                }
            }
            """;

        var after = """
            namespace N;

            using System.Threading;

            public sealed class C
            {
                private readonly Lock gate = new();
                private int count;

                public void M()
                {
                    using (var scope = this.gate.EnterScope())
                    {
                        this.count++;
                    }
                }
            }
            """;
        RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
    }

    [Test]
    public static void LockEnterScopeLocalDisposeInFinally()
    {
        var before = """
            namespace N;

            using System.Threading;

            public sealed class C
            {
                private readonly Lock gate = new();
                private int count;

                public void M()
                {
                    var scope = this.gate.EnterScope();
                    try
                    {
                        this.count++;
                    }
                    finally
                    {
                        ↓scope.Dispose();
                    }
                }
            }
            """;

        var after = """
            namespace N;

            using System.Threading;

            public sealed class C
            {
                private readonly Lock gate = new();
                private int count;

                public void M()
                {
                    using (var scope = this.gate.EnterScope())
                    {
                        this.count++;
                    }
                }
            }
            """;
        RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
    }

    [Test]
    public static void RefStructWithPatternDisposeLocal()
    {
        var before = """
            namespace N;

            public static class C
            {
                public static void M()
                {
                    var p = new P();
                    ↓p.Dispose();
                }
            }
            """;

        var after = """
            namespace N;

            public static class C
            {
                public static void M()
                {
                    using (var p = new P())
                    {
                    }
                }
            }
            """;
        RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, new[] { RefStructPattern, before }, after);
    }

    [Test]
    public static void RefStructImplementingIDisposableLocal()
    {
        var before = """
            namespace N;

            public static class C
            {
                public static void M()
                {
                    var r = new R();
                    ↓r.Dispose();
                }
            }
            """;

        var after = """
            namespace N;

            public static class C
            {
                public static void M()
                {
                    using (var r = new R())
                    {
                    }
                }
            }
            """;
        RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, new[] { RefStructDisposable, before }, after);
    }
}
