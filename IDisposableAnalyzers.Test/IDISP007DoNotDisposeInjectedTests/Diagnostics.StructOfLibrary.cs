namespace IDisposableAnalyzers.Test.IDISP007DoNotDisposeInjectedTests;

using System.Linq;
using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    internal static class StructOfLibrary
    {
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP007DoNotDisposeInjected);

        // A settable property and one that returns by reference give a value that other code also reads.
        [TestCase("using (↓Shared.Instance) { }")]
        [TestCase("using (↓Scope.Settable) { }")]
        [TestCase("using (↓Scope.ByRef) { }")]
        public static void SharedValue(string statements)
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
            RoslynAssert.Diagnostics(new UsingStatementAnalyzer(), ExpectedDiagnostic, code, settings: Settings.Default.WithMetadataReferences(x => x.Append(binary)));
        }
    }
}
