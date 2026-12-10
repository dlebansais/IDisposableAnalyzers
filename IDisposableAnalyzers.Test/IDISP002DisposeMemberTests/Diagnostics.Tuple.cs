namespace IDisposableAnalyzers.Test.IDISP002DisposeMemberTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    internal static class Tuple
    {
        private static readonly FieldAndPropertyDeclarationAnalyzer Analyzer = new();
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP002DisposeMember);

        [TestCase("(FileStream, FileStream)", "(File.OpenRead(file), File.OpenRead(file))", "")]
        [TestCase("(FileStream, FileStream)", "(File.OpenRead(file), File.OpenRead(file))", "this.pair.Item1.Dispose();")]
        [TestCase("(FileStream, FileStream)", "(File.OpenRead(file), File.OpenRead(file))", "this.pair.Item2?.Dispose();")]
        [TestCase("(FileStream A, FileStream B)", "(File.OpenRead(file), File.OpenRead(file))", "this.pair.A.Dispose();")]
        [TestCase("(FileStream A, FileStream B)", "(A: File.OpenRead(file), B: File.OpenRead(file))", "this.pair.Item1.Dispose();")]
        [TestCase("(FileStream, int)", "(File.OpenRead(file), 1)", "")]
        [TestCase("(int, FileStream)", "(1, File.OpenRead(file))", "this.pair.Item1.ToString();")]
        [TestCase("(object, int)", "(File.OpenRead(file), 1)", "")]
        [TestCase("Tuple<FileStream, FileStream>", "Tuple.Create(File.OpenRead(file), File.OpenRead(file))", "")]
        [TestCase("Tuple<FileStream, FileStream>", "Tuple.Create(File.OpenRead(file), File.OpenRead(file))", "(this.pair.Item1 as IDisposable)?.Dispose();")]
        [TestCase("Tuple<FileStream, FileStream>", "new Tuple<FileStream, FileStream>(File.OpenRead(file), File.OpenRead(file))", "this.pair.Item2.Dispose();")]
        [TestCase("Tuple<FileStream, int>", "Tuple.Create(File.OpenRead(file), 1)", "")]
        public static void FieldAssignedInConstructor(string type, string expression, string statement)
        {
            var code = @"
namespace N
{
    using System;
    using System.IO;

    public sealed class C : IDisposable
    {
        ↓private readonly (FileStream, FileStream) pair;

        public object Pair => this.pair;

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

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }

        [TestCase("(FileStream, FileStream)", "(File.OpenRead(string.Empty), File.OpenRead(string.Empty))", "")]
        [TestCase("(FileStream, FileStream)", "(File.OpenRead(string.Empty), File.OpenRead(string.Empty))", "this.pair.Item2.Dispose();")]
        [TestCase("(FileStream Reader, FileStream Writer)", "(File.OpenRead(string.Empty), File.OpenRead(string.Empty))", "this.pair.Writer.Dispose();")]
        [TestCase("Tuple<FileStream, FileStream>", "Tuple.Create(File.OpenRead(string.Empty), File.OpenRead(string.Empty))", "this.pair.Item1.Dispose();")]
        public static void FieldInitializer(string type, string expression, string statement)
        {
            var code = @"
namespace N
{
    using System;
    using System.IO;

    public sealed class C : IDisposable
    {
        ↓private readonly (FileStream, FileStream) pair = (File.OpenRead(string.Empty), File.OpenRead(string.Empty));

        public object Pair => this.pair;

        public void Dispose()
        {
            // statement
        }
    }
}".AssertReplace("(FileStream, FileStream)", type)
  .AssertReplace("(File.OpenRead(string.Empty), File.OpenRead(string.Empty))", expression)
  .AssertReplace("// statement", statement);

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }

        [TestCase("(FileStream, FileStream)", "(File.OpenRead(file), File.OpenRead(file))", "")]
        [TestCase("(FileStream, FileStream)", "(File.OpenRead(file), File.OpenRead(file))", "this.Pair.Item1.Dispose();")]
        [TestCase("(FileStream A, FileStream B)", "(File.OpenRead(file), File.OpenRead(file))", "this.Pair.B.Dispose();")]
        [TestCase("Tuple<FileStream, FileStream>", "Tuple.Create(File.OpenRead(file), File.OpenRead(file))", "this.Pair.Item2.Dispose();")]
        public static void PropertyAssignedInConstructor(string type, string expression, string statement)
        {
            var code = @"
namespace N
{
    using System;
    using System.IO;

    public sealed class C : IDisposable
    {
        public C(string file)
        {
            this.Pair = (File.OpenRead(file), File.OpenRead(file));
        }

        ↓public (FileStream, FileStream) Pair { get; }

        public void Dispose()
        {
            // statement
        }
    }
}".AssertReplace("(FileStream, FileStream)", type)
  .AssertReplace("(File.OpenRead(file), File.OpenRead(file))", expression)
  .AssertReplace("// statement", statement);

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }

        [TestCase("(FileStream, FileStream)", "(File.OpenRead(string.Empty), File.OpenRead(string.Empty))")]
        [TestCase("Tuple<FileStream, FileStream>", "new Tuple<FileStream, FileStream>(File.OpenRead(string.Empty), File.OpenRead(string.Empty))")]
        public static void PropertyInitializer(string type, string expression)
        {
            var code = @"
namespace N
{
    using System;
    using System.IO;

    public sealed class C : IDisposable
    {
        ↓public (FileStream, FileStream) Pair { get; } = (File.OpenRead(string.Empty), File.OpenRead(string.Empty));

        public void Dispose()
        {
            this.Pair.Item1.Dispose();
        }
    }
}".AssertReplace("(FileStream, FileStream)", type)
  .AssertReplace("(File.OpenRead(string.Empty), File.OpenRead(string.Empty))", expression);

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }

        [Test]
        public static void FieldAssignedFromLocal()
        {
            var code = @"
namespace N
{
    using System;
    using System.IO;

    public sealed class C : IDisposable
    {
        ↓private readonly (FileStream, int) pair;

        public object Pair => this.pair;

        public C(string file)
        {
            var stream = File.OpenRead(file);
            this.pair = (stream, 1);
        }

        public void Dispose()
        {
        }
    }
}";

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }

        [Test]
        public static void FieldAssignedInMethod()
        {
            var code = @"
namespace N
{
    using System;
    using System.IO;

    public sealed class C : IDisposable
    {
        ↓private (FileStream, FileStream) pair;

        public void M(string file)
        {
            this.pair = (File.OpenRead(file), File.OpenRead(file));
        }

        public void Dispose()
        {
            this.pair.Item1?.Dispose();
        }
    }
}";

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }

        [Test]
        public static void DisposeBool()
        {
            var code = @"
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
                this.pair.Item1.Dispose();
            }
        }
    }
}";

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }

        [Test]
        public static void TearDownMissingElement()
        {
            var code = @"
namespace N
{
    using System.IO;
    using NUnit.Framework;

    public class Tests
    {
        ↓private (FileStream, FileStream) pair;

        [SetUp]
        public void SetUp()
        {
            this.pair = (File.OpenRead(string.Empty), File.OpenRead(string.Empty));
        }

        [TearDown]
        public void TearDown()
        {
            this.pair.Item1.Dispose();
        }
    }
}";

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }
    }
}
