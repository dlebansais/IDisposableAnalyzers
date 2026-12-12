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

    [TestCase("this.OnEvent(() => ↓File.OpenRead(path));")]
    [TestCase("this.Subscribe(() => ↓File.OpenRead(path));")]
    [TestCase("this.Subscribe(x => ↓File.OpenRead(x));")]
    public static void WhenCreationIsTheBodyOfAVoidLambdaPassedToADisposableCall(string statement)
    {
        var code = @"
namespace N
{
    using System;
    using System.IO;
    using System.Reactive.Disposables;

    public sealed class C : IDisposable
    {
        private readonly CompositeDisposable disposables = new();

        public C(string path)
        {
            STATEMENT
        }

        public void M(string path)
        {
            STATEMENT
        }

        public void Dispose() => this.disposables.Dispose();

        private C OnEvent(Action action)
        {
            action();
            return this;
        }

        private IDisposable Subscribe(Action action) => this.disposables;

        private IDisposable Subscribe(Action<string> action) => this.disposables;
    }
}".AssertReplace("STATEMENT", statement);

        RoslynAssert.NoFix(Analyzer, AddUsingFix, ExpectedDiagnostic, code);
        RoslynAssert.NoFix(Analyzer, CreateAndAssignFieldFix, ExpectedDiagnostic, code);
        RoslynAssert.NoFix(Analyzer, AddToCompositeDisposableFix, ExpectedDiagnostic, code);
    }

    [TestCase("this.member = Wrap(↓File.OpenRead(path));")]
    [TestCase("local = Wrap(↓File.OpenRead(path));")]
    public static void AddUsingWhenResultIsUsedLater(string statement)
    {
        var code = """
            namespace N
            {
                using System;
                using System.IO;

                public class C
                {
                    private IDisposable? member = new StringReader(string.Empty);

                    public IDisposable? M(string path)
                    {
                        IDisposable? local = null;
                        if (path.Length > 0)
                        {
                            path.ToString();
                        }

                        return local ?? this.member;
                    }

                    private static IDisposable Wrap(Stream stream)
                    {
                        Console.WriteLine(stream.Length);
                        return new StringReader(string.Empty);
                    }
                }
            }
            """.AssertReplace("path.ToString();", statement);

        RoslynAssert.NoFix(Analyzer, AddUsingFix, ExpectedDiagnostic, code);
    }
}
