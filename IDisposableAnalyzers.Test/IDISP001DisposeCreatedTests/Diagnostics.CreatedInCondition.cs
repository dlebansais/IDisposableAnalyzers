namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    internal static class CreatedInCondition
    {
        private static readonly ArgumentAnalyzer ArgumentAnalyzer = new();
        private static readonly AssignmentAnalyzer AssignmentAnalyzer = new();
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP001DisposeCreated);

        private const string Disposable = """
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

        private const string Code = """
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
            """;

        // The value can exist when the branch that handles it does not run.
        [TestCase("if (Try(↓out d)) { flag.ToString(); }")]
        [TestCase("if (Try(↓out d)) { flag.ToString(); } else { d?.Dispose(); }")]
        [TestCase("if (!Try(↓out d)) { d?.Dispose(); }")]
        [TestCase("if (Try(↓out d)) { if (flag) { d?.Dispose(); } }")]
        [TestCase("if (Try(↓out d) && flag) { using (d) { } }")]
        [TestCase("if (Try(↓out d) && d?.Count > 1) { using (d) { } }")]
        [TestCase("if (!Try(↓out d) || flag) { flag.ToString(); } else { using (d) { } }")]
        [TestCase("if (Open(↓out d) == 0 && flag) { using (d) { } }")]
        [TestCase("if (Try(↓out d).Equals(flag)) { using (d) { } }")]
        public static void NotHandledWhenCreatedByOutArgument(string statement)
        {
            RoslynAssert.Diagnostics(ArgumentAnalyzer, ExpectedDiagnostic, Disposable, Code.AssertReplace("STATEMENT", statement));
        }

        [TestCase("if ((↓d = Create())?.Count > 1) { using (d) { } }")]
        [TestCase("if ((↓d = Create()) is { Count: 2 }) { using (d) { } }")]
        [TestCase("if ((↓d = Create()) != null && flag) { using (d) { } }")]
        [TestCase("if ((↓d = Create()) is null) { d?.Dispose(); }")]
        public static void NotHandledWhenCreatedByAssignment(string statement)
        {
            RoslynAssert.Diagnostics(AssignmentAnalyzer, ExpectedDiagnostic, Disposable, Code.AssertReplace("STATEMENT", statement));
        }
    }
}
