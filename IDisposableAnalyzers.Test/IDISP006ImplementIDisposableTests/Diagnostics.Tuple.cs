namespace IDisposableAnalyzers.Test.IDISP006ImplementIDisposableTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    internal static class Tuple
    {
        [TestCase("(FileStream, FileStream)", "(File.OpenRead(string.Empty), File.OpenRead(string.Empty))")]
        [TestCase("(FileStream A, int B)", "(File.OpenRead(string.Empty), 1)")]
        [TestCase("System.Tuple<FileStream, FileStream>", "System.Tuple.Create(File.OpenRead(string.Empty), File.OpenRead(string.Empty))")]
        [TestCase("System.Tuple<int, FileStream>", "new System.Tuple<int, FileStream>(1, File.OpenRead(string.Empty))")]
        public static void FieldInitializer(string type, string expression)
        {
            var code = @"
namespace N
{
    using System.IO;

    public sealed class C
    {
        ↓private readonly (FileStream, FileStream) pair = (File.OpenRead(string.Empty), File.OpenRead(string.Empty));

        public object Pair => this.pair;
    }
}".AssertReplace("(FileStream, FileStream)", type)
  .AssertReplace("(File.OpenRead(string.Empty), File.OpenRead(string.Empty))", expression);

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic.WithMessage("Implement IDisposable"), code);
        }

        [TestCase("(FileStream, FileStream)", "(File.OpenRead(file), File.OpenRead(file))")]
        [TestCase("System.Tuple<FileStream, FileStream>", "System.Tuple.Create(File.OpenRead(file), File.OpenRead(file))")]
        public static void PropertyAssignedInConstructor(string type, string expression)
        {
            var code = @"
namespace N
{
    using System.IO;

    public sealed class C
    {
        public C(string file)
        {
            this.Pair = (File.OpenRead(file), File.OpenRead(file));
        }

        ↓public (FileStream, FileStream) Pair { get; }
    }
}".AssertReplace("(FileStream, FileStream)", type)
  .AssertReplace("(File.OpenRead(file), File.OpenRead(file))", expression);

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }

        [Test]
        public static void AsyncOnlyElements()
        {
            var code = @"
namespace N
{
    public sealed class C
    {
        ↓private readonly (AsyncOnly, int) pair = (new AsyncOnly(), 1);

        public object Pair => this.pair;
    }
}";

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic.WithMessage("Implement IAsyncDisposable"), Types, code);
        }
    }
}
