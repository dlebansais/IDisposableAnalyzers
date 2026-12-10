namespace IDisposableAnalyzers.Test.IDISP017PreferUsingTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class CodeFix
{
    [Test]
    public static void LocalDeclaredBeforeDisposeUsedInStatementAfter()
    {
        var before = @"
namespace N
{
    using System;
    using System.IO;

    public sealed class C
    {
        public void M()
        {
            var stream = File.OpenRead(string.Empty);
            var b = stream.ReadByte();
            ↓stream.Dispose();
            Console.WriteLine(b);
        }
    }
}";

        var after = @"
namespace N
{
    using System;
    using System.IO;

    public sealed class C
    {
        public void M()
        {
            int b;
            using (var stream = File.OpenRead(string.Empty))
            {
                b = stream.ReadByte();
            }

            Console.WriteLine(b);
        }
    }
}";
        RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
    }

    [TestCase("ReadToEnd()", "string")]
    [TestCase("ReadLine()", "string?")]
    public static void ReferenceTypeLocalDeclaredBeforeDisposeUsedInStatementAfter(string call, string type)
    {
        var before = @"
namespace N
{
    using System;
    using System.IO;

    public static class C
    {
        public static void M(string path)
        {
            var reader = new StreamReader(path);
            var text = reader.ReadToEnd();
            ↓reader.Dispose();
            Console.WriteLine(text);
        }
    }
}".AssertReplace("ReadToEnd()", call);

        var after = @"
namespace N
{
    using System;
    using System.IO;

    public static class C
    {
        public static void M(string path)
        {
            string text;
            using (var reader = new StreamReader(path))
            {
                text = reader.ReadToEnd();
            }

            Console.WriteLine(text);
        }
    }
}".AssertReplace("string text", $"{type} text").AssertReplace("ReadToEnd()", call);
        RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
    }
}
