namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid<T>
{
    private const string PatternRefStruct = """
        namespace N;

        public ref struct P
        {
            public void Dispose()
            {
            }
        }
        """;

    [Test]
    public static void LockStatement()
    {
        var code = """
            namespace N;

            using System.Threading;

            public sealed class C
            {
                private readonly Lock gate = new();
                private int count;

                public void M()
                {
                    lock (this.gate)
                    {
                        this.count++;
                    }
                }
            }
            """;

        RoslynAssert.Valid(Analyzer, Descriptor, code);
    }

    [Test]
    public static void UsingLockEnterScope()
    {
        var code = """
            namespace N;

            using System.Threading;

            public sealed class C
            {
                private readonly Lock gate = new();
                private int count;

                public void M()
                {
                    using var scope = this.gate.EnterScope();
                    this.count++;
                }
            }
            """;

        RoslynAssert.Valid(Analyzer, Descriptor, code);
    }

    [Test]
    public static void LockEnterScopeDisposed()
    {
        var code = """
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
                    scope.Dispose();
                }
            }
            """;

        RoslynAssert.Valid(Analyzer, Descriptor, code);
    }

    [Test]
    public static void LockEnterScopeDisposedInFinally()
    {
        var code = """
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
                        scope.Dispose();
                    }
                }
            }
            """;

        RoslynAssert.Valid(Analyzer, Descriptor, code);
    }

    [Test]
    public static void RefStructWithPatternDisposeDisposed()
    {
        var code = """
            namespace N;

            public static class C
            {
                public static void M()
                {
                    var p = new P();
                    p.Dispose();
                }
            }
            """;

        RoslynAssert.Valid(Analyzer, Descriptor, PatternRefStruct, code);
    }
}
