namespace IDisposableAnalyzers.Test.IDISP025SealDisposableTests;

using System;
using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static class CodeFixMembers
{
    private static readonly ClassDeclarationAnalyzer Analyzer = new();
    private static readonly SealFix Fix = new();
    private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP025SealDisposable);

    [TestCase("public virtual event EventHandler? E;", "public event EventHandler? E;")]
    [TestCase("protected virtual event EventHandler? E;", "private event EventHandler? E;")]
    [TestCase("protected event EventHandler? E;", "private event EventHandler? E;")]
    [TestCase("protected internal event EventHandler? E;", "internal event EventHandler? E;")]
    public static void EventField(string before, string after)
    {
        var beforeCode = $$"""
            namespace N;

            using System;

            public class ↓C : IDisposable
            {
                {{before}}

                public void Dispose()
                {
                    E?.Invoke(this, EventArgs.Empty);
                }
            }
            """;

        var afterCode = $$"""
            namespace N;

            using System;

            public sealed class C : IDisposable
            {
                {{after}}

                public void Dispose()
                {
                    E?.Invoke(this, EventArgs.Empty);
                }
            }
            """;
        RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, beforeCode, afterCode);
        RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, beforeCode.Replace("class", "record", StringComparison.Ordinal), afterCode.Replace("class", "record", StringComparison.Ordinal));
    }

    [TestCase("public virtual int this[int i] => i;", "public int this[int i] => i;")]
    [TestCase("protected virtual int this[int i] => i;", "private int this[int i] => i;")]
    [TestCase("protected int this[int i] { get => i; private set { } }", "private int this[int i] { get => i; set { } }")]
    [TestCase("public int this[int i] { get => i; protected set { } }", "public int this[int i] { get => i; private set { } }")]
    public static void Indexer(string before, string after)
    {
        var beforeCode = $$"""
            namespace N;

            using System;

            public class ↓C : IDisposable
            {
                {{before}}

                public void Dispose()
                {
                }
            }
            """;

        var afterCode = $$"""
            namespace N;

            using System;

            public sealed class C : IDisposable
            {
                {{after}}

                public void Dispose()
                {
                }
            }
            """;
        RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, beforeCode, afterCode);
        RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, beforeCode.Replace("class", "record", StringComparison.Ordinal), afterCode.Replace("class", "record", StringComparison.Ordinal));
    }

    [TestCase("protected C() { }", "private C() { }")]
    [TestCase("protected internal C() { }", "internal C() { }")]
    [TestCase("public C() { }", "public C() { }")]
    public static void Constructor(string before, string after)
    {
        var beforeCode = $$"""
            namespace N;

            using System;

            public class ↓C : IDisposable
            {
                {{before}}

                public void Dispose()
                {
                }
            }
            """;

        var afterCode = $$"""
            namespace N;

            using System;

            public sealed class C : IDisposable
            {
                {{after}}

                public void Dispose()
                {
                }
            }
            """;
        RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, beforeCode, afterCode);
        RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, beforeCode.Replace("class", "record", StringComparison.Ordinal), afterCode.Replace("class", "record", StringComparison.Ordinal));
    }

    [TestCase("protected virtual int P { get; private protected set; }", "private int P { get; set; }")]
    [TestCase("protected int P { get; protected private set; }", "private int P { get; set; }")]
    [TestCase("protected virtual int this[int i] { get => i; private protected set { } }", "private int this[int i] { get => i; set { } }")]
    [TestCase("public int P { get; private protected set; }", "public int P { get; private set; }")]
    public static void PrivateProtectedAccessor(string before, string after)
    {
        var beforeCode = $$"""
            namespace N;

            using System;

            public class ↓C : IDisposable
            {
                {{before}}

                public void Dispose()
                {
                }
            }
            """;

        var afterCode = $$"""
            namespace N;

            using System;

            public sealed class C : IDisposable
            {
                {{after}}

                public void Dispose()
                {
                }
            }
            """;
        RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, beforeCode, afterCode);
        RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, beforeCode.Replace("class", "record", StringComparison.Ordinal), afterCode.Replace("class", "record", StringComparison.Ordinal));
    }

    [TestCase("public override string ToString() => string.Empty;", "public override string ToString() => string.Empty;")]
    public static void OverriddenMember(string before, string after)
    {
        var beforeCode = $$"""
            namespace N;

            using System;

            public class ↓C : IDisposable
            {
                {{before}}

                public void Dispose()
                {
                }
            }
            """;

        var afterCode = $$"""
            namespace N;

            using System;

            public sealed class C : IDisposable
            {
                {{after}}

                public void Dispose()
                {
                }
            }
            """;
        RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, beforeCode, afterCode);
        RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, beforeCode.Replace("class", "record", StringComparison.Ordinal), afterCode.Replace("class", "record", StringComparison.Ordinal));
    }
}
