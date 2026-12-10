namespace IDisposableAnalyzers.Test.IDISP025SealDisposableTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static class CodeFix
{
    private static readonly ClassDeclarationAnalyzer Analyzer = new();
    private static readonly SealFix Fix = new();
    private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP025SealDisposable);

    [Test]
    public static void IDisposable()
    {
        var before = """
            namespace N;

            using System;

            public class ↓C : IDisposable
            {
                public void Dispose()
                {
                }
            }
            """;

        var after = """
            namespace N;

            using System;

            public sealed class C : IDisposable
            {
                public void Dispose()
                {
                }
            }
            """;
        RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
    }

    [Test]
    public static void Record()
    {
        var before = """
            namespace N;

            using System;

            public record ↓R : IDisposable
            {
                public void Dispose()
                {
                }
            }
            """;

        var after = """
            namespace N;

            using System;

            public sealed record R : IDisposable
            {
                public void Dispose()
                {
                }
            }
            """;
        RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
    }

    [Test]
    public static void RecordWithProtectedVirtualMember()
    {
        var before = """
            namespace N;

            using System;

            public partial record class ↓R(int P) : IDisposable
            {
                public void Dispose()
                {
                }

                protected virtual void M()
                {
                }
            }
            """;

        var after = """
            namespace N;

            using System;

            public sealed partial record class R(int P) : IDisposable
            {
                public void Dispose()
                {
                }

                private void M()
                {
                }
            }
            """;
        RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
    }

    [TestCase("class")]
    [TestCase("record")]
    public static void NoFixWhenDerivedTypeExists(string kind)
    {
        var code = $$"""
            namespace N;

            using System;

            public {{kind}} ↓C : IDisposable
            {
                public void Dispose()
                {
                }
            }

            public {{kind}} D : C
            {
            }
            """;
        RoslynAssert.NoFix(Analyzer, Fix, ExpectedDiagnostic, code);
    }

    [TestCase("protected virtual void M() { }")]
    [TestCase("protected void M() { }")]
    [TestCase("public virtual void M() { }")]
    [TestCase("public int P { get; protected set; }")]
    [TestCase("protected virtual event System.EventHandler? E { add { } remove { } }")]
    [TestCase("protected class Nested { }")]
    public static void NoFixWhenOtherPartHasMemberToRewrite(string member)
    {
        var part1 = """
            namespace N;

            using System;

            public partial class ↓C : IDisposable
            {
                public void Dispose()
                {
                }
            }
            """;

        var part2 = $$"""
            namespace N;

            public partial class C
            {
                {{member}}
            }
            """;
        RoslynAssert.NoFix(Analyzer, Fix, ExpectedDiagnostic, part1, part2);
    }

    [Test]
    public static void PartialWhenOtherPartHasNoMemberToRewrite()
    {
        var part1 = """
            namespace N;

            using System;

            public partial class ↓C : IDisposable
            {
                public void Dispose()
                {
                }
            }
            """;

        var part2 = """
            namespace N;

            public partial class C
            {
                public override string ToString() => string.Empty;

                private void M()
                {
                }
            }
            """;

        var after1 = """
            namespace N;

            using System;

            public sealed partial class C : IDisposable
            {
                public void Dispose()
                {
                }
            }
            """;
        RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, new[] { part1, part2 }, new[] { after1, part2 });
    }

    [TestCase("class", "class")]
    [TestCase("class", "struct")]
    [TestCase("class", "interface")]
    [TestCase("class", "record")]
    [TestCase("class", "enum")]
    [TestCase("record", "class")]
    [TestCase("record", "struct")]
    public static void ProtectedNestedType(string kind, string nestedKind)
    {
        var before = $$"""
            namespace N;

            using System;

            public {{kind}} ↓C : IDisposable
            {
                public void Dispose()
                {
                }

                protected {{nestedKind}} Nested
                {
                }
            }
            """;

        var after = $$"""
            namespace N;

            using System;

            public sealed {{kind}} C : IDisposable
            {
                public void Dispose()
                {
                }

                private {{nestedKind}} Nested
                {
                }
            }
            """;
        RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
    }

    [TestCase("class")]
    [TestCase("record")]
    public static void ProtectedNestedDelegate(string kind)
    {
        var before = $$"""
            namespace N;

            using System;

            public {{kind}} ↓C : IDisposable
            {
                public void Dispose()
                {
                }

                protected delegate void D();
            }
            """;

        var after = $$"""
            namespace N;

            using System;

            public sealed {{kind}} C : IDisposable
            {
                public void Dispose()
                {
                }

                private delegate void D();
            }
            """;
        RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
    }

    [Test]
    public static void ProtectedNestedTypeKeepsItsMembers()
    {
        var before = """
            namespace N;

            using System;

            public class ↓C : IDisposable
            {
                public void Dispose()
                {
                }

                protected class Nested
                {
                    protected virtual void M()
                    {
                    }
                }
            }
            """;

        var after = """
            namespace N;

            using System;

            public sealed class C : IDisposable
            {
                public void Dispose()
                {
                }

                private class Nested
                {
                    protected virtual void M()
                    {
                    }
                }
            }
            """;
        RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
    }
}
