namespace IDisposableAnalyzers.Test.IDISP002DisposeMemberTests;

using System.Linq;
using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    internal static class TupleReturned
    {
        private static readonly FieldAndPropertyDeclarationAnalyzer Analyzer = new();
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP002DisposeMember);

        [TestCase("")]
        [TestCase("this.pair.Item1.Dispose();")]
        [TestCase("this.pair.Item2.Dispose();")]
        public static void FieldAssignedFromMethod(string statement)
        {
            var code = @"
namespace N
{
    using System;
    using System.IO;

    public sealed class C : IDisposable
    {
        ↓private readonly (FileStream, FileStream) pair;

        public C(string file)
        {
            this.pair = Open(file);
        }

        public void Dispose()
        {
            // statement
        }

        private static (FileStream, FileStream) Open(string file) => (File.OpenRead(file), File.OpenRead(file));
    }
}".AssertReplace("// statement", statement);

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }

        [TestCase("Factory.Create()")]
        [TestCase("Factory.Mixed()")]
        public static void FieldAssignedFromMethodWithoutSource(string expression)
        {
            var code = @"
namespace N
{
    using System;
    using BinaryReference;

    public sealed class C : IDisposable
    {
        ↓private readonly (Disposable, IDisposable) pair = Factory.Create();

        public void Dispose()
        {
            this.pair.Item2.Dispose();
        }
    }
}".AssertReplace("Factory.Create()", expression);

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code, settings: Settings.Default.WithMetadataReferences(x => x.Append(IDISP001DisposeCreatedTests.TupleFactory.Reference)));
        }
    }
}
