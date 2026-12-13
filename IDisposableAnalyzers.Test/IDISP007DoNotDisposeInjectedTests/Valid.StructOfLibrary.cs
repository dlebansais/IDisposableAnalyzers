namespace IDisposableAnalyzers.Test.IDISP007DoNotDisposeInjectedTests;

using System.Linq;
using Gu.Roslyn.Asserts;
using NUnit.Framework;

// ReSharper disable once UnusedTypeParameter
internal static partial class Valid<T>
{
    // Each read of the property gives a copy of the struct.
    [TestCase("using (Scope.New) { }")]
    [TestCase("using (var scope = Scope.New) { }")]
    [TestCase("using var scope = Scope.New;")]
    [TestCase("var scope = Scope.New; scope.Dispose();")]
    [TestCase("Scope.New.Dispose();")]
    public static void StructInStaticPropertyOfLibrary(string statements)
    {
        var binary = BinaryReference.Compile("""
            namespace Library;

            using System;

            public readonly struct Scope : IDisposable
            {
                private static Scope settable;

                public static Scope New => new();

                public static Scope Settable { get => settable; set => settable = value; }

                public static ref Scope ByRef => ref settable;

                public void Dispose()
                {
                }
            }

            public sealed class Shared : IDisposable
            {
                public static Shared Instance { get; } = new();

                public void Dispose()
                {
                }
            }
            """);
        var code = """
            namespace N;

            using Library;

            public static class C
            {
                public static void M()
                {
                    STATEMENTS
                }
            }
            """.AssertReplace("STATEMENTS", statements);
        RoslynAssert.Valid(Analyzer, code, settings: Settings.Default.WithMetadataReferences(x => x.Append(binary)));
    }
}
