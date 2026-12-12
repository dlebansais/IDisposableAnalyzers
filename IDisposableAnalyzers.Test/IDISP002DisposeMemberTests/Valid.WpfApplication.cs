namespace IDisposableAnalyzers.Test.IDISP002DisposeMemberTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid
{
    // https://github.com/DotNetAnalyzers/IDisposableAnalyzers/issues/578
    [Test]
    public static void CreatedInOnStartupAndDisposedInOnExit()
    {
        var code = """
            namespace N
            {
                using System.Windows;

                public class App : Application
                {
                    private Disposable? disposable;

                    protected override void OnStartup(StartupEventArgs e)
                    {
                        base.OnStartup(e);
                        this.disposable = new Disposable();
                    }

                    protected override void OnExit(ExitEventArgs e)
                    {
                        this.disposable?.Dispose();
                        base.OnExit(e);
                    }
                }
            }
            """;
        RoslynAssert.Valid(Analyzer, DisposableCode, code);
    }

    [Test]
    public static void InitializedAndDisposedInOnExit()
    {
        var code = """
            namespace N
            {
                using System.Windows;

                public class App : Application
                {
                    private readonly Disposable disposable = new();

                    protected override void OnExit(ExitEventArgs e) => this.disposable.Dispose();
                }
            }
            """;
        RoslynAssert.Valid(Analyzer, DisposableCode, code);
    }
}
