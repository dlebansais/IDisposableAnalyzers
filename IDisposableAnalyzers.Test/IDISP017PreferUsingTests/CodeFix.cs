namespace IDisposableAnalyzers.Test.IDISP017PreferUsingTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class CodeFix
{
    private static readonly DisposeCallAnalyzer Analyzer = new();
    private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP017PreferUsing);
    private static readonly AddUsingFix Fix = new();

    [Test]
    public static void Local()
    {
        var before = @"
namespace N
{
    using System.IO;

    public sealed class C
    {
        public void M()
        {
            var stream = File.OpenRead(string.Empty);
            var b = stream.ReadByte();
            ↓stream.Dispose();
        }
    }
}";

        var after = @"
namespace N
{
    using System.IO;

    public sealed class C
    {
        public void M()
        {
            using (var stream = File.OpenRead(string.Empty))
            {
                var b = stream.ReadByte();
            }
        }
    }
}";
        RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
    }

    [Test]
    public static void InitializedLocalDisposeInFinally()
    {
        var before = @"
namespace N
{
    using System.IO;

    public class C
    {
        public void M()
        {
            var stream = File.OpenRead(string.Empty);
            try
            {
                var b = stream.ReadByte();
            }
            finally
            {
                ↓stream.Dispose();
            }
        }
    }
}";

        var after = @"
namespace N
{
    using System.IO;

    public class C
    {
        public void M()
        {
            using (var stream = File.OpenRead(string.Empty))
            {
                var b = stream.ReadByte();
            }
        }
    }
}";
        RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
    }

    [Test]
    public static void AssignedInTryDisposeInFinally()
    {
        var before = @"
namespace N
{
    using System.IO;

    public class C
    {
        public void M()
        {
            FileStream stream = null;
            try
            {
                stream = File.OpenRead(string.Empty);
                var b = stream.ReadByte();
            }
            finally
            {
                ↓stream.Dispose();
            }
        }
    }
}";

        var after = @"
namespace N
{
    using System.IO;

    public class C
    {
        public void M()
        {
            using (var stream = File.OpenRead(string.Empty))
            {
                var b = stream.ReadByte();
            }
        }
    }
}";
        RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
    }

    [Test]
    public static void LocalDeclaredBeforeDisposeUsedAfter()
    {
        var before = @"
namespace N
{
    using System.IO;

    public sealed class C
    {
        public int M()
        {
            var stream = File.OpenRead(string.Empty);
            var b = stream.ReadByte();
            ↓stream.Dispose();
            return b;
        }
    }
}";

        var after = @"
namespace N
{
    using System.IO;

    public sealed class C
    {
        public int M()
        {
            int b;
            using (var stream = File.OpenRead(string.Empty))
            {
                b = stream.ReadByte();
            }

            return b;
        }
    }
}";
        RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
    }

    [Test]
    public static void LocalsDeclaredBeforeDisposeUsedAfterInNestedStatement()
    {
        var before = @"
namespace N
{
    using System.IO;

    public sealed class C
    {
        public int M(bool condition)
        {
            var stream = File.OpenRead(string.Empty);
            var b = stream.ReadByte();
            var length = stream.Length;
            ↓stream.Dispose();
            if (condition)
            {
                return b + (int)length;
            }

            return b;
        }
    }
}";

        var after = @"
namespace N
{
    using System.IO;

    public sealed class C
    {
        public int M(bool condition)
        {
            int b;
            long length;
            using (var stream = File.OpenRead(string.Empty))
            {
                b = stream.ReadByte();
                length = stream.Length;
            }

            if (condition)
            {
                return b + (int)length;
            }

            return b;
        }
    }
}";
        RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
    }

    [Test]
    public static void ExplicitlyTypedLocalsDeclaredBeforeDisposeOneUsedAfter()
    {
        var before = @"
namespace N
{
    using System.IO;

    public sealed class C
    {
        public long M()
        {
            var stream = File.OpenRead(string.Empty);
            int a = stream.ReadByte(), b = stream.ReadByte();
            long length = stream.Length + a;
            ↓stream.Dispose();
            return length + b;
        }
    }
}";

        var after = @"
namespace N
{
    using System.IO;

    public sealed class C
    {
        public long M()
        {
            int a, b;
            long length;
            using (var stream = File.OpenRead(string.Empty))
            {
                a = stream.ReadByte();
                b = stream.ReadByte();
                length = stream.Length + a;
            }

            return length + b;
        }
    }
}";
        RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
    }

    [Test]
    public static void NoFixWhenAnonymousLocalDeclaredBeforeDisposeUsedAfter()
    {
        var code = @"
namespace N
{
    using System.IO;

    public sealed class C
    {
        public int M()
        {
            var stream = File.OpenRead(string.Empty);
            var x = new { B = stream.ReadByte() };
            ↓stream.Dispose();
            return x.B;
        }
    }
}";

        RoslynAssert.NoFix(Analyzer, Fix, ExpectedDiagnostic, code);
    }

    [Test]
    public static void NoFixWhenLocalUsedBetweenDeclarationAndTryDisposeInFinally()
    {
        var code = @"
namespace N
{
    using System.IO;

    public sealed class C
    {
        public void M()
        {
            var stream = File.OpenRead(string.Empty);
            stream.ReadByte();
            try
            {
                stream.ReadByte();
            }
            finally
            {
                ↓stream.Dispose();
            }
        }
    }
}";

        RoslynAssert.NoFix(Analyzer, Fix, ExpectedDiagnostic, code);
    }

    [Test]
    public static void NoFixWhenLocalUsedInDeclarationBetweenDeclarationAndTryDisposeInFinally()
    {
        var code = @"
namespace N
{
    using System.IO;

    public sealed class C
    {
        public int M()
        {
            var stream = File.OpenRead(string.Empty);
            var length = stream.Length;
            try
            {
                return stream.ReadByte() + (int)length;
            }
            finally
            {
                ↓stream.Dispose();
            }
        }
    }
}";

        RoslynAssert.NoFix(Analyzer, Fix, ExpectedDiagnostic, code);
    }

    [Test]
    public static void NoFixWhenTryDisposeInFinallyInNestedBlock()
    {
        var code = @"
namespace N
{
    using System.IO;

    public sealed class C
    {
        public void M(bool b)
        {
            var stream = File.OpenRead(string.Empty);
            if (b)
            {
                try
                {
                    stream.ReadByte();
                }
                finally
                {
                    ↓stream.Dispose();
                }
            }

            stream.ReadByte();
        }
    }
}";

        RoslynAssert.NoFix(Analyzer, Fix, ExpectedDiagnostic, code);
    }
}
