namespace IDisposableAnalyzers.Test.IDISP002DisposeMemberTests;

using System.Linq;
using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid
{
    internal static class TupleReturned
    {
        [Test]
        public static void FieldAssignedFromMethodDisposed()
        {
            var code = @"
namespace N
{
    using System;
    using System.IO;

    public sealed class C : IDisposable
    {
        private readonly (FileStream, FileStream) pair;

        public C(string file)
        {
            this.pair = Open(file);
        }

        public void Dispose()
        {
            this.pair.Item1.Dispose();
            this.pair.Item2.Dispose();
        }

        private static (FileStream, FileStream) Open(string file) => (File.OpenRead(file), File.OpenRead(file));
    }
}";

            RoslynAssert.Valid(Analyzer, code);
        }

        [Test]
        public static void FieldAssignedFromMethodReturningCached()
        {
            var code = @"
namespace N
{
    using System;
    using System.IO;

    public sealed class C : IDisposable
    {
        private static readonly FileStream Cached = File.OpenRead(string.Empty);

        private readonly (FileStream, FileStream) pair = Get();

        public void Dispose()
        {
        }

        private static (FileStream, FileStream) Get() => (Cached, Cached);
    }
}";

            RoslynAssert.Valid(Analyzer, code);
        }

        [TestCase("Factory.Find()", "")]
        [TestCase("Factory.Mixed()", "this.pair.Item1.Dispose();")]
        [TestCase("Factory.Create()", "this.pair.Item1.Dispose(); this.pair.Item2.Dispose();")]
        public static void FieldAssignedFromMethodWithoutSource(string expression, string statements)
        {
            var code = @"
namespace N
{
    using System;
    using BinaryReference;

    public sealed class C : IDisposable
    {
        private readonly (Disposable, IDisposable) pair = Factory.Find();

        public void Dispose()
        {
            // statements
        }
    }
}".AssertReplace("Factory.Find()", expression)
  .AssertReplace("// statements", statements);

            RoslynAssert.Valid(Analyzer, code, settings: Settings.Default.WithMetadataReferences(x => x.Append(IDISP001DisposeCreatedTests.TupleFactory.Reference)));
        }
    }
}
