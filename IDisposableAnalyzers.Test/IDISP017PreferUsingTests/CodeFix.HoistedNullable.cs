namespace IDisposableAnalyzers.Test.IDISP017PreferUsingTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class CodeFix
{
    [TestCase("null", "string?")]
    [TestCase("string.Empty", "string")]
    public static void HoistedVarAssignedInOtherSwitchSection(string value, string type)
    {
        var before = @"
namespace N
{
    using System;
    using System.IO;

    public static class C
    {
        public static void M(int i)
        {
            switch (i)
            {
                case 1:
                    var stream = File.OpenRead(string.Empty);
                    var text = stream.ReadByte().ToString();
                    ↓stream.Dispose();
                    Console.WriteLine(text);
                    break;
                case 2:
                    text = null;
                    Console.WriteLine(text);
                    break;
            }
        }
    }
}".AssertReplace("text = null", $"text = {value}");

        var after = @"
namespace N
{
    using System;
    using System.IO;

    public static class C
    {
        public static void M(int i)
        {
            switch (i)
            {
                case 1:
                    string? text;
                    using (var stream = File.OpenRead(string.Empty))
                    {
                        text = stream.ReadByte().ToString();
                    }

                    Console.WriteLine(text);
                    break;
                case 2:
                    text = null;
                    Console.WriteLine(text);
                    break;
            }
        }
    }
}".AssertReplace("string? text", $"{type} text").AssertReplace("text = null", $"text = {value}");
        RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
    }

    [TestCase("(text, n) = (null, 1);")]
    [TestCase("((text, n), n) = ((null, 1), 2);")]
    public static void HoistedVarAssignedNullByDeconstruction(string assignment)
    {
        var before = @"
namespace N
{
    using System;
    using System.IO;

    public static class C
    {
        public static void M()
        {
            var stream = File.OpenRead(string.Empty);
            var text = stream.ReadByte().ToString();
            ↓stream.Dispose();
            int n;
            (text, n) = (null, 1);
            Console.WriteLine(text);
        }
    }
}".AssertReplace("(text, n) = (null, 1);", assignment);

        var after = @"
namespace N
{
    using System;
    using System.IO;

    public static class C
    {
        public static void M()
        {
            string? text;
            using (var stream = File.OpenRead(string.Empty))
            {
                text = stream.ReadByte().ToString();
            }

            int n;
            (text, n) = (null, 1);
            Console.WriteLine(text);
        }
    }
}".AssertReplace("(text, n) = (null, 1);", assignment);
        RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
    }
}
