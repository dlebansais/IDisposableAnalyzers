namespace IDisposableAnalyzers.Test.IDISP006ImplementIDisposableTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    [TestCase("")]
    [TestCase("protected override void OnExit(System.Windows.ExitEventArgs e) => base.OnExit(e);")]
    [TestCase("public void OnExit() => this.disposable?.Dispose();")]
    public static void CreatedInOnStartupAndNotDisposedInOnExit(string method)
    {
        var code = """
            namespace N
            {
                using System.Windows;

                public class App : Application
                {
                    ↓private SyncOnly? disposable;

                    protected override void OnStartup(StartupEventArgs e)
                    {
                        base.OnStartup(e);
                        this.disposable = new SyncOnly();
                    }

                    METHOD
                }
            }
            """.AssertReplace("METHOD", method);
        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, Types, code);
    }
}
