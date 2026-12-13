namespace IDisposableAnalyzers.Test.IDISP007DoNotDisposeInjectedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    internal static class StaticProperty
    {
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP007DoNotDisposeInjected);

        [TestCase("public static FileStream Shared { get; } = File.OpenRead(\"a\");")]
        [TestCase("public static FileStream Shared { get; set; } = File.OpenRead(\"a\");")]
        [TestCase("public static FileStream Shared => stream ??= File.OpenRead(\"a\");")]
        [TestCase("public static FileStream Shared => stream ?? (stream = File.OpenRead(\"a\"));")]
        [TestCase("public static FileStream Shared => field ??= File.OpenRead(\"a\");")]
        [TestCase("public static FileStream? Shared => stream;")]
        [TestCase("public static FileStream? Shared => new C().instance;")]
        [TestCase("public static FileStream Shared { get { if (stream is null) { stream = File.OpenRead(\"a\"); } return stream; } }")]
        [TestCase("public static FileStream Shared { get { var local = stream; if (local is null) { local = File.OpenRead(\"a\"); stream = local; } return local; } }")]
        [TestCase("public static FileStream Shared { get { if (stream is { } existing) { return existing; } var created = File.OpenRead(\"a\"); stream = created; return created; } }")]
        [TestCase("public static FileStream Shared => stream is { } existing ? existing : stream = File.OpenRead(\"a\");")]
        [TestCase("public static FileStream Shared => System.Threading.LazyInitializer.EnsureInitialized(ref stream, () => File.OpenRead(\"a\"));")]
        [TestCase("private static readonly System.Lazy<FileStream> Lazy = new(() => File.OpenRead(\"a\")); public static FileStream Shared => Lazy.Value;")]
        [TestCase("public static FileStream Shared => stream = File.OpenRead(\"a\");")]
        [TestCase("public static FileStream Shared { get { var created = File.OpenRead(\"a\"); stream = created; return created; } }")]
        [TestCase("public static FileStream Shared => Get(); private static FileStream Get() { var created = File.OpenRead(\"a\"); stream = created; return created; }")]
        [TestCase("public static FileStream Shared => Get(ref stream); private static FileStream Get(ref FileStream? location) { location ??= File.OpenRead(\"a\"); return location; }")]
        [TestCase("private static readonly System.Collections.Generic.Dictionary<int, FileStream> Map = new(); public static FileStream Shared { get { var created = File.OpenRead(\"a\"); Map[1] = created; return created; } }")]
        [TestCase("private static readonly System.Collections.Generic.Dictionary<int, FileStream> Map = new(); public static FileStream Shared { get { var created = File.OpenRead(\"a\"); Map.Add(1, created); return created; } }")]
        [TestCase("private static readonly System.Collections.Concurrent.ConcurrentDictionary<int, FileStream> Map = new(); public static FileStream Shared { get { var created = File.OpenRead(\"a\"); Map.TryAdd(1, created); return created; } }")]
        public static void UsingSharedValue(string property)
        {
            var declaration = """
                namespace N;

                using System.IO;

                public class C
                {
                    private static FileStream? stream = File.OpenRead("b");
                    private FileStream? instance = File.OpenRead("c");

                    public static FileStream Shared { get; } = File.OpenRead("a");

                    public void M()
                    {
                        _ = stream;
                        _ = this.instance;
                        using var local = ↓Shared;
                    }
                }
                """.AssertReplace("public static FileStream Shared { get; } = File.OpenRead(\"a\");", property);

            RoslynAssert.Diagnostics(new LocalDeclarationAnalyzer(), ExpectedDiagnostic, declaration);

            var statement = declaration.AssertReplace("using var local = ↓Shared;", "using (↓Shared) { }");
            RoslynAssert.Diagnostics(new UsingStatementAnalyzer(), ExpectedDiagnostic, statement);
        }

        [Test]
        public static void UsingStructInStaticAutoProperty()
        {
            var code = """
                namespace N;

                using System;

                public readonly struct Buffer1 : IDisposable
                {
                    public static Buffer1 Shared { get; } = new();

                    public void Dispose()
                    {
                    }
                }

                public static class C
                {
                    public static void M()
                    {
                        using var b = ↓Buffer1.Shared;
                    }
                }
                """;

            RoslynAssert.Diagnostics(new LocalDeclarationAnalyzer(), ExpectedDiagnostic, code);
        }

        [TestCase("last = stream;")]
        public static void UsingValueKeptInOtherFile(string statement)
        {
            var factory = """
                namespace N;

                using System.IO;

                public static class Factory
                {
                    private static FileStream? last;

                    public static int Length => (int)(last?.Length ?? 0);

                    public static void Reset() => last = null;

                    public static FileStream Make()
                    {
                        var stream = File.OpenRead("a");
                        STATEMENT
                        return stream;
                    }
                }
                """.AssertReplace("STATEMENT", statement);

            var code = """
                namespace N;

                using System.IO;

                public static class C
                {
                    private static FileStream P => Factory.Make();

                    public static void M()
                    {
                        using var stream = ↓P;
                    }
                }
                """;

            RoslynAssert.Diagnostics(new LocalDeclarationAnalyzer(), ExpectedDiagnostic, factory, code);
        }
    }
}
