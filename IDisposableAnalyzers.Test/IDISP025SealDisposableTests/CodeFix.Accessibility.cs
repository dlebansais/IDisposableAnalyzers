namespace IDisposableAnalyzers.Test.IDISP025SealDisposableTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static class CodeFixAccessibility
{
    private static readonly ClassDeclarationAnalyzer Analyzer = new();
    private static readonly SealFix Fix = new();
    private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP025SealDisposable);

    [TestCase("class", "protected internal", "internal")]
    [TestCase("class", "internal protected", "internal")]
    [TestCase("class", "private protected", "private")]
    [TestCase("class", "protected private", "private")]
    [TestCase("class", "protected internal virtual", "internal")]
    [TestCase("record", "protected internal", "internal")]
    [TestCase("record", "private protected", "private")]
    public static void CombinedProtectedAccessibility(string kind, string before, string after)
    {
        var beforeCode = $$"""
            namespace N;

            using System;

            public {{kind}} ↓C : IDisposable
            {
                {{before}} int M() => 1;

                {{before}} int P { get; set; }

                public void Dispose()
                {
                }
            }
            """;

        var afterCode = $$"""
            namespace N;

            using System;

            public sealed {{kind}} C : IDisposable
            {
                {{after}} int M() => 1;

                {{after}} int P { get; set; }

                public void Dispose()
                {
                }
            }
            """;
        RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, beforeCode, afterCode);
    }

    [TestCase("protected internal", "internal")]
    [TestCase("private protected", "private")]
    public static void CombinedProtectedNestedType(string before, string after)
    {
        var beforeCode = $$"""
            namespace N;

            using System;

            public class ↓C : IDisposable
            {
                public void Dispose()
                {
                }

                {{before}} class Nested
                {
                }
            }
            """;

        var afterCode = $$"""
            namespace N;

            using System;

            public sealed class C : IDisposable
            {
                public void Dispose()
                {
                }

                {{after}} class Nested
                {
                }
            }
            """;
        RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, beforeCode, afterCode);
    }

    [TestCase("protected internal", "internal set;", "internal", "set;")]
    [TestCase("internal protected", "internal set;", "internal", "set;")]
    [TestCase("protected internal", "private protected set;", "internal", "private set;")]
    [TestCase("protected internal", "protected set;", "internal", "private set;")]
    [TestCase("private protected", "private set;", "private", "set;")]
    public static void CombinedProtectedAccessibilityWithAccessor(string before, string setterBefore, string after, string setterAfter)
    {
        var beforeCode = $$"""
            namespace N;

            using System;

            public class ↓C : IDisposable
            {
                {{before}} int P { get; {{setterBefore}} }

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
                {{after}} int P { get; {{setterAfter}} }

                public void Dispose()
                {
                }
            }
            """;
        RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, beforeCode, afterCode);
    }
}
