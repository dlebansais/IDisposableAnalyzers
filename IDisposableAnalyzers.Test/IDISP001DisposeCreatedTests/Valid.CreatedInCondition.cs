namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid<T>
{
    private const string DisposableWithCount = """
        namespace N
        {
            using System;

            public class Disposable : IDisposable
            {
                public int Count => 1;

                public void Dispose()
                {
                }
            }
        }
        """;

    // The other branch runs when the value is not created, so it has nothing to dispose.
    [TestCase("if (Try(out d)) { using (d) { } }")]
    [TestCase("if (Try(out d)) { d?.Dispose(); }")]
    [TestCase("if (Try(out d)) { return d; }")]
    [TestCase("if (Try(out d)) { using var e = d; }")]
    [TestCase("if (Try(out d)) { this.list.Add(d); }")]
    [TestCase("d = null; d?.ToString(); if (Try(out var x)) { using (x) { } }")]
    [TestCase("d = null; d?.ToString(); if (Try(out var x)) { using (x) { } } else { flag.ToString(); }")]
    [TestCase("if ((Try(out d))) { using (d) { } }")]
    [TestCase("if (Try(out d) == true) { using (d) { } }")]
    [TestCase("if (Try(out d) is true) { using (d) { } }")]
    [TestCase("if (!Try(out d)) { flag.ToString(); } else { using (d) { } }")]
    [TestCase("if (Try(out d) == false) { flag.ToString(); } else { using (d) { } }")]
    [TestCase("if (flag && Try(out d)) { using (d) { } }")]
    [TestCase("if (Try(out d) && d != null) { using (d) { } }")]
    [TestCase("if (Try(out d) && d is not null) { using (d) { } }")]
    [TestCase("if (!Try(out d) || d is null) { flag.ToString(); } else { using (d) { } }")]
    [TestCase("if (!flag || !Try(out d)) { flag.ToString(); } else { using (d) { } }")]
    [TestCase("if (Open(out d) == 0) { using (d) { } }")]
    [TestCase("if (Open(out d) >= 0) { using (d) { } }")]
    [TestCase("if (Open(out d) != 0) { flag.ToString(); } else { using (d) { } }")]
    [TestCase("if ((d = Create()) != null) { using (d) { } }")]
    [TestCase("if ((d = Create()) is not null) { using (d) { } }")]
    [TestCase("if ((d = Create()) is { }) { using (d) { } }")]
    [TestCase("if ((d = Create()) is null) { flag.ToString(); } else { using (d) { } }")]
    [TestCase("if (flag) { flag.ToString(); } else if (Try(out d)) { using (d) { } }")]
    public static void CreatedInConditionAndHandledInBranch(string statement)
    {
        var code = """
            namespace N
            {
                using System.Collections.Generic;

                public class C
                {
                    private readonly List<Disposable?> list = new();

                    public Disposable? M(bool flag)
                    {
                        Disposable? d;
                        STATEMENT
                        return null;
                    }

                    private static bool Try(out Disposable? created)
                    {
                        created = new Disposable();
                        return true;
                    }

                    private static int Open(out Disposable? created)
                    {
                        created = new Disposable();
                        return 0;
                    }

                    private static Disposable? Create() => new Disposable();
                }
            }
            """.AssertReplace("STATEMENT", statement);
        RoslynAssert.Valid(Analyzer, DisposableWithCount, code);
    }
}
