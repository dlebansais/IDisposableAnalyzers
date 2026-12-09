namespace IDisposableAnalyzers.Test.IDISP004DoNotIgnoreCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid
{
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

        RoslynAssert.Valid(Analyzer, code);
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
                    using (this.gate.EnterScope())
                    {
                        this.count++;
                    }
                }
            }
            """;

        RoslynAssert.Valid(Analyzer, code);
    }
}
