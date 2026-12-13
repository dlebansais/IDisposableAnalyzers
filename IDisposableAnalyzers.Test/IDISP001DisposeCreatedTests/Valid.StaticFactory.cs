namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

// ReSharper disable once UnusedTypeParameter
internal static partial class Valid<T>
{
    // The value may exist already: the name does not tell that the method creates it, or the method is known to look for it.
    [TestCase("System.Diagnostics.Process.GetCurrentProcess()")]
    [TestCase("System.Security.Principal.WindowsIdentity.GetCurrent()")]
    [TestCase("System.Windows.Interop.HwndSource.FromHwnd(System.IntPtr.Zero)")]
    [TestCase("System.Windows.Forms.Control.FromHandle(System.IntPtr.Zero)!")]
    [TestCase("N.Source.Parse(text)")]
    public static void StaticMethodThatReturnsItsOwnType(string expression)
    {
        var source = """
            namespace N
            {
                using System;

                public sealed class Source : IDisposable
                {
                    private static readonly Source Instance = new Source();

                    public static Source Parse(string text) => text.Length > 0 ? Instance : throw new ArgumentException(nameof(text));

                    public void Dispose()
                    {
                    }
                }
            }
            """;
        var code = """
            namespace N
            {
                public static class C
                {
                    public static string? M(string text)
                    {
                        var value = EXPRESSION;
                        return value.ToString() + text;
                    }
                }
            }
            """.AssertReplace("EXPRESSION", expression);

        RoslynAssert.Valid(Analyzer, Descriptor, source, code);
    }

    [Test]
    public static void StaticFactoryInUsing()
    {
        var code = """
            namespace N
            {
                using System.Text.Json;

                public static class C
                {
                    public static int M(string json)
                    {
                        using var document = JsonDocument.Parse(json);
                        return document.RootElement.GetInt32();
                    }
                }
            }
            """;

        RoslynAssert.Valid(Analyzer, Descriptor, code);
    }
}
