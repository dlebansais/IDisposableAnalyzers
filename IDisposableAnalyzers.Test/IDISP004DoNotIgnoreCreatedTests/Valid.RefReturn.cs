namespace IDisposableAnalyzers.Test.IDISP004DoNotIgnoreCreatedTests;

using System.Linq;
using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid
{
    private const string RefReturnLibrary = """
        namespace Library;

        using System;
        using System.IO;

        public sealed class Slots
        {
            private static FileStream stream = File.OpenRead("a");

            public static ref FileStream Shared() => ref stream;

            public static ref readonly FileStream SharedReadOnly() => ref stream;

            public static ref (FileStream First, int Second) SharedTuple() => throw new NotSupportedException();

            public ref FileStream CreateSlot() => ref stream;
        }
        """;

    [TestCase("return Slots.Shared().Length;")]
    [TestCase("return Slots.SharedReadOnly().Length;")]
    [TestCase("return new Slots().CreateSlot().Length;")]
    [TestCase("return Use(ref Slots.Shared());")]
    [TestCase("return Read(Slots.Shared());")]
    [TestCase("var stream = Slots.Shared(); return stream.Length;")]
    [TestCase("ref var stream = ref Slots.Shared(); return stream.Length;")]
    [TestCase("var (stream, n) = Slots.SharedTuple(); return stream.Length + n;")]
    public static void RefReturnOfLibrary(string statements)
    {
        var binary = BinaryReference.Compile(RefReturnLibrary);
        var code = """
            namespace N;

            using System.IO;
            using Library;

            public static class C
            {
                public static long M()
                {
                    STATEMENTS
                }

                public static long Use(ref FileStream stream) => stream.Length;

                public static long Read(FileStream stream) => stream.Length;
            }
            """.AssertReplace("STATEMENTS", statements);
        RoslynAssert.Valid(Analyzer, code, settings: Settings.Default.WithMetadataReferences(x => x.Append(binary)));
        RoslynAssert.Valid(new LocalDeclarationAnalyzer(), code, settings: Settings.Default.WithMetadataReferences(x => x.Append(binary)));
    }

    [Test]
    public static void RefReturnOfInterface()
    {
        var code = """
            namespace N;

            using System.IO;

            public interface ISlots
            {
                ref FileStream CreateSlot();
            }

            public static class C
            {
                public static long M(ISlots slots) => slots.CreateSlot().Length;

                public static long Local(ISlots slots)
                {
                    var stream = slots.CreateSlot();
                    return stream.Length;
                }
            }
            """;
        RoslynAssert.Valid(Analyzer, code);
        RoslynAssert.Valid(new LocalDeclarationAnalyzer(), code);
    }
}
