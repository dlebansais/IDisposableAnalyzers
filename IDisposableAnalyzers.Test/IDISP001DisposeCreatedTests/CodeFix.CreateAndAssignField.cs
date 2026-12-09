namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class CodeFix
{
    internal static class CreateAndAssignField
    {
        private static readonly LocalDeclarationAnalyzer Analyzer = new();
        private static readonly CreateAndAssignFieldFix Fix = new();
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP001DisposeCreated);

        [Test]
        public static void LocalExplicitTypeToFieldInCtor()
        {
            var before = @"
namespace N
{
    using System;
    using System.IO;

    internal sealed class C
    {
        internal C()
        {
            ↓Stream stream = File.OpenRead(string.Empty);
        }
    }
}";

            var after = @"
namespace N
{
    using System;
    using System.IO;

    internal sealed class C
    {
        private readonly Stream stream;

        internal C()
        {
            this.stream = File.OpenRead(string.Empty);
        }
    }
}";
            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
            RoslynAssert.FixAll(Analyzer, Fix, ExpectedDiagnostic, before, after);
        }

        [Test]
        public static void LocalVarToFieldInCtor()
        {
            var before = @"
namespace N
{
    using System;
    using System.IO;

    public sealed class C
    {
        public C()
        {
            ↓var stream = File.OpenRead(string.Empty);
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
        private readonly FileStream stream;

        public C()
        {
            this.stream = File.OpenRead(string.Empty);
        }
    }
}";
            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
            RoslynAssert.FixAll(Analyzer, Fix, ExpectedDiagnostic, before, after);
        }

        [Test]
        public static void LocalToStaticFieldInStaticCtor()
        {
            var before = @"
namespace N
{
    using System;
    using System.IO;

    internal sealed class C
    {
        static C()
        {
            ↓var stream = File.OpenRead(string.Empty);
        }
    }
}";

            var after = @"
namespace N
{
    using System;
    using System.IO;

    internal sealed class C
    {
        private static readonly FileStream stream;

        static C()
        {
            stream = File.OpenRead(string.Empty);
        }
    }
}";
            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
            RoslynAssert.FixAll(Analyzer, Fix, ExpectedDiagnostic, before, after);
        }

        [Test]
        public static void LocalStillUsedToUnderscoreFieldInCtor()
        {
            var before = @"
namespace N
{
    using System;
    using System.IO;

    public sealed class C
    {
        private readonly int _value;

        public C(int value)
        {
            _value = value;
            ↓var stream = File.OpenRead(string.Empty);
            stream.ReadByte();
        }

        public int Value => _value;
    }
}";

            var after = @"
namespace N
{
    using System;
    using System.IO;

    public sealed class C
    {
        private readonly int _value;
        private readonly FileStream _stream;

        public C(int value)
        {
            _value = value;
            _stream = File.OpenRead(string.Empty);
            _stream.ReadByte();
        }

        public int Value => _value;
    }
}";
            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
        }

        [Test]
        public static void LocalStillUsedToFieldInCtor()
        {
            var before = @"
namespace N
{
    using System;
    using System.IO;

    public sealed class C
    {
        public C()
        {
            ↓var stream = File.OpenRead(string.Empty);
            stream.ReadByte();
            Action action = () => stream.ReadByte();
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
        private readonly FileStream stream;

        public C()
        {
            this.stream = File.OpenRead(string.Empty);
            this.stream.ReadByte();
            Action action = () => this.stream.ReadByte();
        }
    }
}";
            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
        }
    }
}
