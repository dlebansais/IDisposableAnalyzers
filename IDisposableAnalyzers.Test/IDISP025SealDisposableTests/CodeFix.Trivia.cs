namespace IDisposableAnalyzers.Test.IDISP025SealDisposableTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static class CodeFixTrivia
{
    private static readonly ClassDeclarationAnalyzer Analyzer = new();
    private static readonly SealFix Fix = new();
    private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP025SealDisposable);

    [TestCase("class")]
    [TestCase("record")]
    public static void RegionAndDocumentation(string kind)
    {
        var before = $$"""
            namespace N;

            using System;

            public {{kind}} ↓C : IDisposable
            {
                #region Helpers
                /// <summary>Logs the text.</summary>
                protected virtual void Log(string text)
                {
                }
                #endregion

                public void Dispose()
                {
                }
            }
            """;

        var after = $$"""
            namespace N;

            using System;

            public sealed {{kind}} C : IDisposable
            {
                #region Helpers
                /// <summary>Logs the text.</summary>
                private void Log(string text)
                {
                }
                #endregion

                public void Dispose()
                {
                }
            }
            """;
        RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
    }

    [TestCase("class")]
    [TestCase("record")]
    public static void VirtualBeforeProtected(string kind)
    {
        var before = $$"""
            namespace N;

            using System;

            public {{kind}} ↓C : IDisposable
            {
                #region Helpers
                /// <summary>Logs the text.</summary>
                virtual protected void Log(string text)
                {
                }
                #endregion

                public void Dispose()
                {
                }
            }
            """;

        var after = $$"""
            namespace N;

            using System;

            public sealed {{kind}} C : IDisposable
            {
                #region Helpers
                /// <summary>Logs the text.</summary>
                private void Log(string text)
                {
                }
                #endregion

                public void Dispose()
                {
                }
            }
            """;
        RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
    }

    [Test]
    public static void VirtualBeforePublic()
    {
        var before = """
            namespace N;

            using System;

            public class ↓C : IDisposable
            {
                #region Helpers
                /// <summary>Logs the text.</summary>
                virtual public void Log(string text)
                {
                }
                #endregion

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
                #region Helpers
                /// <summary>Logs the text.</summary>
                public void Log(string text)
                {
                }
                #endregion

                public void Dispose()
                {
                }
            }
            """;
        RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
    }

    [TestCase("class")]
    [TestCase("record")]
    public static void DirectiveAndComment(string kind)
    {
        var before = $$"""
            namespace N;

            using System;

            public {{kind}} ↓C : IDisposable
            {
                #if !FOO
                protected void M1()
                {
                }
                #endif

                // Comment 2.
                protected virtual void M2()
                {
                }

                public void Dispose()
                {
                }
            }
            """;

        var after = $$"""
            namespace N;

            using System;

            public sealed {{kind}} C : IDisposable
            {
                #if !FOO
                private void M1()
                {
                }
                #endif

                // Comment 2.
                private void M2()
                {
                }

                public void Dispose()
                {
                }
            }
            """;
        RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
    }

    [Test]
    public static void AttributeBeforeModifiers()
    {
        var before = """
            namespace N;

            using System;

            public class ↓C : IDisposable
            {
                /// <summary>The text.</summary>
                [Obsolete]
                // Comment.
                protected virtual string Text => string.Empty;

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
                /// <summary>The text.</summary>
                [Obsolete]
                // Comment.
                private string Text => string.Empty;

                public void Dispose()
                {
                }
            }
            """;
        RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
    }

    [Test]
    public static void FieldAndNestedType()
    {
        var before = """
            namespace N;

            using System;

            public class ↓C : IDisposable
            {
                /// <summary>The number.</summary>
                protected const int Number = 1;

                /// <summary>The nested type.</summary>
                protected class Nested
                {
                }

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
                /// <summary>The number.</summary>
                private const int Number = 1;

                /// <summary>The nested type.</summary>
                private class Nested
                {
                }

                public void Dispose()
                {
                }
            }
            """;
        RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
    }

    [Test]
    public static void CommentBeforeAccessor()
    {
        var before = """
            namespace N;

            using System;

            public class ↓C : IDisposable
            {
                protected int P
                {
                    get;

                    // Comment.
                    private set;
                }

                public int Q
                {
                    get;

                    // Comment.
                    protected set;
                }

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
                private int P
                {
                    get;

                    // Comment.
                    set;
                }

                public int Q
                {
                    get;

                    // Comment.
                    private set;
                }

                public void Dispose()
                {
                }
            }
            """;
        RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
    }

    [TestCase("class")]
    [TestCase("record")]
    public static void DocumentedTypeWithoutModifier(string kind)
    {
        var before = $$"""
            namespace N;

            using System;

            /// <summary>The type.</summary>
            {{kind}} ↓C : IDisposable
            {
                public void Dispose()
                {
                }
            }
            """;

        var after = $$"""
            namespace N;

            using System;

            /// <summary>The type.</summary>
            sealed {{kind}} C : IDisposable
            {
                public void Dispose()
                {
                }
            }
            """;
        RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
    }

    [TestCase("class")]
    [TestCase("record")]
    public static void DocumentedPartialTypeWithoutOtherModifier(string kind)
    {
        var before = $$"""
            namespace N;

            using System;

            /// <summary>The type.</summary>
            partial {{kind}} ↓C : IDisposable
            {
                public void Dispose()
                {
                }
            }
            """;

        var after = $$"""
            namespace N;

            using System;

            /// <summary>The type.</summary>
            sealed partial {{kind}} C : IDisposable
            {
                public void Dispose()
                {
                }
            }
            """;
        RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
    }
}
