namespace IDisposableAnalyzers.Test.IDISP004DoNotIgnoreCreatedTests;

using Gu.Roslyn.Asserts;
using Microsoft.CodeAnalysis.CodeFixes;
using NUnit.Framework;

internal static class NoFix
{
    private static readonly CreationAnalyzer Analyzer = new();
    private static readonly CodeFixProvider AddUsingFix = new AddUsingFix();
    private static readonly CodeFixProvider CreateAndAssignFieldFix = new CreateAndAssignFieldFix();
    private static readonly CodeFixProvider AddToCompositeDisposableFix = new AddToCompositeDisposableFix();
    private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP004DoNotIgnoreCreated);

    [Test]
    public static void WhenArgument()
    {
        var code = @"
namespace N
{
    using System.IO;

    public class C
    {
        internal static string? M()
        {
            return Meh(↓File.OpenRead(string.Empty));
        }

        private static string? Meh(Stream stream) => stream.ToString();
    }
}";

        RoslynAssert.NoFix(Analyzer, AddUsingFix, ExpectedDiagnostic, code);
        RoslynAssert.NoFix(Analyzer, CreateAndAssignFieldFix, ExpectedDiagnostic, code);
        RoslynAssert.NoFix(Analyzer, AddToCompositeDisposableFix, ExpectedDiagnostic, code);
    }

    [TestCase("Console.WriteLine(↓File.OpenRead(path).Length);")]
    [TestCase("Console.WriteLine(↓File.OpenRead(path));")]
    [TestCase("_ = Math.Abs(↓File.OpenRead(path).Length);")]
    public static void WhenCreationIsPartOfNonDisposableStatement(string statement)
    {
        var code = @"
namespace N
{
    using System;
    using System.IO;
    using System.Reactive.Disposables;

    public sealed class C
    {
        private readonly CompositeDisposable disposables = new();

        public C(string path)
        {
            STATEMENT
        }
    }
}".AssertReplace("STATEMENT", statement);

        RoslynAssert.NoFix(Analyzer, AddUsingFix, ExpectedDiagnostic, code);
        RoslynAssert.NoFix(Analyzer, CreateAndAssignFieldFix, ExpectedDiagnostic, code);
        RoslynAssert.NoFix(Analyzer, AddToCompositeDisposableFix, ExpectedDiagnostic, code);
    }
}
