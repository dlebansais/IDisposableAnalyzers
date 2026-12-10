namespace IDisposableAnalyzers.Test.IDISP002DisposeMemberTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class CodeFix
{
    internal static class Tuple
    {
        private static readonly FieldAndPropertyDeclarationAnalyzer Analyzer = new();
        private static readonly DisposeMemberFix Fix = new();
        private static readonly DisposeInTearDownFix TearDownFix = new();
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP002DisposeMember);

        [TestCase("(FileStream, FileStream)", "(File.OpenRead(file), File.OpenRead(file))", "", "this.pair.Item1.Dispose();\r\n            this.pair.Item2.Dispose();")]
        [TestCase("(FileStream, FileStream)", "(File.OpenRead(file), File.OpenRead(file))", "this.pair.Item1.Dispose();", "this.pair.Item1.Dispose();\r\n            this.pair.Item2.Dispose();")]
        [TestCase("(FileStream Reader, FileStream Writer)", "(File.OpenRead(file), File.OpenRead(file))", "", "this.pair.Reader.Dispose();\r\n            this.pair.Writer.Dispose();")]
        [TestCase("(FileStream, int)", "(File.OpenRead(file), 1)", "", "this.pair.Item1.Dispose();")]
        [TestCase("(int, FileStream)", "(1, File.OpenRead(file))", "", "this.pair.Item2.Dispose();")]
        [TestCase("(object, int)", "(File.OpenRead(file), 1)", "", "(this.pair.Item1 as IDisposable)?.Dispose();")]
        [TestCase("Tuple<FileStream, FileStream>", "Tuple.Create(File.OpenRead(file), File.OpenRead(file))", "this.pair.Item2.Dispose();", "this.pair.Item2.Dispose();\r\n            this.pair.Item1.Dispose();")]
        [TestCase("Tuple<FileStream, int>", "new Tuple<FileStream, int>(File.OpenRead(file), 1)", "", "this.pair.Item1.Dispose();")]
        public static void Field(string type, string expression, string statement, string fixedStatements)
        {
            var before = @"
namespace N
{
    using System;
    using System.IO;

    public sealed class C : IDisposable
    {
        ↓private readonly (FileStream, FileStream) pair;

        public C(string file)
        {
            this.pair = (File.OpenRead(file), File.OpenRead(file));
        }

        public void Dispose()
        {
            // statement
        }
    }
}".AssertReplace("(FileStream, FileStream)", type)
  .AssertReplace("(File.OpenRead(file), File.OpenRead(file))", expression)
  .AssertReplace("// statement", statement);

            var after = @"
namespace N
{
    using System;
    using System.IO;

    public sealed class C : IDisposable
    {
        private readonly (FileStream, FileStream) pair;

        public C(string file)
        {
            this.pair = (File.OpenRead(file), File.OpenRead(file));
        }

        public void Dispose()
        {
            // statements
        }
    }
}".AssertReplace("(FileStream, FileStream)", type)
  .AssertReplace("(File.OpenRead(file), File.OpenRead(file))", expression)
  .AssertReplace("// statements", fixedStatements);

            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
        }

        [Test]
        public static void FieldWithoutNullableContext()
        {
            var before = @"
#nullable disable
namespace N
{
    using System;
    using System.IO;

    public sealed class C : IDisposable
    {
        ↓private readonly (FileStream, FileStream) pair;

        public C(string file)
        {
            this.pair = (File.OpenRead(file), File.OpenRead(file));
        }

        public void Dispose()
        {
        }
    }
}";

            var after = @"
#nullable disable
namespace N
{
    using System;
    using System.IO;

    public sealed class C : IDisposable
    {
        private readonly (FileStream, FileStream) pair;

        public C(string file)
        {
            this.pair = (File.OpenRead(file), File.OpenRead(file));
        }

        public void Dispose()
        {
            this.pair.Item1?.Dispose();
            this.pair.Item2?.Dispose();
        }
    }
}";

            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
        }

        [Test]
        public static void Property()
        {
            var before = @"
namespace N
{
    using System;
    using System.IO;

    public sealed class C : IDisposable
    {
        ↓public (FileStream A, FileStream B) Pair { get; } = (File.OpenRead(string.Empty), File.OpenRead(string.Empty));

        public void Dispose()
        {
        }
    }
}";

            var after = @"
namespace N
{
    using System;
    using System.IO;

    public sealed class C : IDisposable
    {
        public (FileStream A, FileStream B) Pair { get; } = (File.OpenRead(string.Empty), File.OpenRead(string.Empty));

        public void Dispose()
        {
            this.Pair.A.Dispose();
            this.Pair.B.Dispose();
        }
    }
}";

            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
        }

        [Test]
        public static void ExpressionBodiedDispose()
        {
            var before = @"
namespace N
{
    using System;
    using System.IO;

    public sealed class C : IDisposable
    {
        ↓private readonly (FileStream, FileStream) pair = (File.OpenRead(string.Empty), File.OpenRead(string.Empty));

        public void Dispose() => this.pair.Item1.Dispose();
    }
}";

            var after = @"
namespace N
{
    using System;
    using System.IO;

    public sealed class C : IDisposable
    {
        private readonly (FileStream, FileStream) pair = (File.OpenRead(string.Empty), File.OpenRead(string.Empty));

        public void Dispose()
        {
            this.pair.Item1.Dispose();
            this.pair.Item2.Dispose();
        }
    }
}";

            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
        }

        [Test]
        public static void DisposeBool()
        {
            var before = @"
namespace N
{
    using System;
    using System.IO;

    public class C : IDisposable
    {
        ↓private readonly (FileStream, FileStream) pair = (File.OpenRead(string.Empty), File.OpenRead(string.Empty));

        public void Dispose()
        {
            this.Dispose(true);
            GC.SuppressFinalize(this);
        }

        protected virtual void Dispose(bool disposing)
        {
            if (disposing)
            {
            }
        }
    }
}";

            var after = @"
namespace N
{
    using System;
    using System.IO;

    public class C : IDisposable
    {
        private readonly (FileStream, FileStream) pair = (File.OpenRead(string.Empty), File.OpenRead(string.Empty));

        public void Dispose()
        {
            this.Dispose(true);
            GC.SuppressFinalize(this);
        }

        protected virtual void Dispose(bool disposing)
        {
            if (disposing)
            {
                this.pair.Item1.Dispose();
                this.pair.Item2.Dispose();
            }
        }
    }
}";

            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
        }

        [Test]
        public static void TearDown()
        {
            var before = @"
namespace N
{
    using System.IO;
    using NUnit.Framework;

    public class Tests
    {
        ↓private (FileStream, FileStream) pair;

        public object Pair => this.pair;

        [SetUp]
        public void SetUp()
        {
            this.pair = (File.OpenRead(string.Empty), File.OpenRead(string.Empty));
        }

        [TearDown]
        public void TearDown()
        {
        }
    }
}";

            var after = @"
namespace N
{
    using System.IO;
    using NUnit.Framework;

    public class Tests
    {
        private (FileStream, FileStream) pair;

        public object Pair => this.pair;

        [SetUp]
        public void SetUp()
        {
            this.pair = (File.OpenRead(string.Empty), File.OpenRead(string.Empty));
        }

        [TearDown]
        public void TearDown()
        {
            this.pair.Item1.Dispose();
            this.pair.Item2.Dispose();
        }
    }
}";

            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
            RoslynAssert.NoFix(Analyzer, TearDownFix, ExpectedDiagnostic, before);
        }

        [Test]
        public static void NoFixInDisposeAsync()
        {
            var code = @"
namespace N
{
    using System;
    using System.IO;
    using System.Threading.Tasks;

    public sealed class C : IAsyncDisposable
    {
        ↓private readonly (FileStream, FileStream) pair = (File.OpenRead(string.Empty), File.OpenRead(string.Empty));

        public object Pair => this.pair;

        public ValueTask DisposeAsync() => default;
    }
}";

            RoslynAssert.NoFix(Analyzer, Fix, ExpectedDiagnostic, code);
        }
    }
}
