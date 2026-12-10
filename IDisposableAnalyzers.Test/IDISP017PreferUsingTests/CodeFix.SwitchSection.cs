namespace IDisposableAnalyzers.Test.IDISP017PreferUsingTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class CodeFix
{
    [Test]
    public static void DisposeInSwitchSection()
    {
        var before = @"
namespace N
{
    using System.IO;

    public sealed class C
    {
        public void M(int i)
        {
            switch (i)
            {
                case 0:
                    var stream = File.OpenRead(string.Empty);
                    stream.ReadByte();
                    ↓stream.Dispose();
                    break;
                default:
                    break;
            }
        }
    }
}";

        var after = @"
namespace N
{
    using System.IO;

    public sealed class C
    {
        public void M(int i)
        {
            switch (i)
            {
                case 0:
                    using (var stream = File.OpenRead(string.Empty))
                    {
                        stream.ReadByte();
                    }

                    break;
                default:
                    break;
            }
        }
    }
}";
        RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
    }

    [Test]
    public static void DisposeInSwitchSectionLocalUsedAfterDispose()
    {
        var before = @"
namespace N
{
    using System.IO;

    public sealed class C
    {
        public int M(int i)
        {
            switch (i)
            {
                case 0:
                    var stream = File.OpenRead(string.Empty);
                    var b = stream.ReadByte();
                    ↓stream.Dispose();
                    return b;
                default:
                    return 0;
            }
        }
    }
}";

        var after = @"
namespace N
{
    using System.IO;

    public sealed class C
    {
        public int M(int i)
        {
            switch (i)
            {
                case 0:
                    int b;
                    using (var stream = File.OpenRead(string.Empty))
                    {
                        b = stream.ReadByte();
                    }

                    return b;
                default:
                    return 0;
            }
        }
    }
}";
        RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
    }

    [Test]
    public static void DisposeInSwitchSectionLocalUsedInOtherSection()
    {
        var before = @"
namespace N
{
    using System.IO;

    public sealed class C
    {
        public int M(int i)
        {
            switch (i)
            {
                case 0:
                    var stream = File.OpenRead(string.Empty);
                    var b = stream.ReadByte();
                    ↓stream.Dispose();
                    return b;
                default:
                    b = 1;
                    return b;
            }
        }
    }
}";

        var after = @"
namespace N
{
    using System.IO;

    public sealed class C
    {
        public int M(int i)
        {
            switch (i)
            {
                case 0:
                    int b;
                    using (var stream = File.OpenRead(string.Empty))
                    {
                        b = stream.ReadByte();
                    }

                    return b;
                default:
                    b = 1;
                    return b;
            }
        }
    }
}";
        RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
    }
}
