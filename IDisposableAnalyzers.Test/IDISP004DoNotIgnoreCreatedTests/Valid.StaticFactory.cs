namespace IDisposableAnalyzers.Test.IDISP004DoNotIgnoreCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid
{
    [TestCase("System.Diagnostics.Process.GetCurrentProcess().Id")]
    [TestCase("System.Security.Principal.WindowsIdentity.GetCurrent().Name")]
    [TestCase("System.Windows.Interop.HwndSource.FromHwnd(System.IntPtr.Zero).Handle")]
    [TestCase("System.Text.Json.JsonDocument.Parse(text)")]
    public static void StaticMethodThatReturnsItsOwnType(string expression)
    {
        var code = """
            namespace N
            {
                public static class C
                {
                    public static object M(string text) => EXPRESSION;
                }
            }
            """.AssertReplace("EXPRESSION", expression);

        RoslynAssert.Valid(Analyzer, code);
    }
}
