namespace IDisposableAnalyzers.Test.IDISP017PreferUsingTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class CodeFix
{
    [Test]
    public static void NoFixWhenDeclarationHasOtherDeclarators()
    {
        var code = @"
namespace N
{
    using System.IO;

    public sealed class C
    {
        public Stream M()
        {
            Stream a = File.OpenRead(string.Empty), b = File.OpenRead(string.Empty);
            a.ReadByte();
            ↓a.Dispose();
            b.ReadByte();
            return b;
        }
    }
}";

        RoslynAssert.NoFix(Analyzer, Fix, ExpectedDiagnostic, code);
    }

    [Test]
    public static void NoFixWhenDeclarationHasOtherDeclaratorsAndDisposeInFinally()
    {
        var code = @"
namespace N
{
    using System.IO;

    public sealed class C
    {
        public Stream M()
        {
            Stream a = File.OpenRead(string.Empty), b = File.OpenRead(string.Empty);
            try
            {
                a.ReadByte();
            }
            finally
            {
                ↓a.Dispose();
            }

            b.ReadByte();
            return b;
        }
    }
}";

        RoslynAssert.NoFix(Analyzer, Fix, ExpectedDiagnostic, code);
    }
}
