namespace IDisposableAnalyzers.Test.IDISP017PreferUsingTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class CodeFix
{
    [TestCase("Print();", "Console.WriteLine(stream.Length)")]
    [TestCase("Print();", "Console.WriteLine(nameof(stream))")]
    public static void NoFixWhenLocalFunctionAfterDisposeUsesLocal(string call, string body)
    {
        var code = @"
namespace N
{
    using System;
    using System.IO;

    public static class C
    {
        public static void M()
        {
            var stream = File.OpenRead(string.Empty);
            Print();
            ↓stream.Dispose();

            void Print() => Console.WriteLine(stream.Length);
        }
    }
}".AssertReplace("Print();", call).AssertReplace("Console.WriteLine(stream.Length)", body);

        RoslynAssert.NoFix(Analyzer, Fix, ExpectedDiagnostic, code);
    }
}
