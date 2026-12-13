namespace IDisposableAnalyzers.Test.IDISP007DoNotDisposeInjectedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid<T>
{
    [TestCase("public static Buffer1 Empty => default;")]
    [TestCase("public static Buffer1 Empty => default(Buffer1);")]
    [TestCase("public static Buffer1 Empty => new();")]
    [TestCase("public static Buffer1 Empty { get { return default; } }")]
    [TestCase("public static Buffer1 Empty { get => new Buffer1(); }")]
    public static void StaticPropertyReturningNewStruct(string property)
    {
        var buffer = """
            namespace N;

            using System;

            public readonly struct Buffer1 : IDisposable
            {
                public static Buffer1 Empty => default;

                public void Dispose()
                {
                }
            }
            """.AssertReplace("public static Buffer1 Empty => default;", property);

        var code = """
            namespace N;

            public class C
            {
                public void Declaration()
                {
                    using var b = Buffer1.Empty;
                }

                public void Statement()
                {
                    using (var b = Buffer1.Empty)
                    {
                    }
                }

                public void Expression()
                {
                    using (Buffer1.Empty)
                    {
                    }
                }

                public void Call()
                {
                    Buffer1.Empty.Dispose();
                }
            }
            """;

        RoslynAssert.Valid(Analyzer, buffer, code);
    }

    [TestCase("private static FileStream Make => File.OpenRead(\"a\");")]
    [TestCase("private static FileStream Make { get { var stream = File.OpenRead(\"a\"); return stream; } }")]
    [TestCase("private static FileStream Make => Create(); private static FileStream Create() => File.OpenRead(\"a\");")]
    [TestCase("private static FileStream Make { get { var stream = File.OpenRead(\"a\"); stream.Position = 1; Count = stream.ReadByte(); return stream; } } private static int Count { get; set; }")]
    [TestCase("private static FileStream Make { get { FileStream stream; stream = File.OpenRead(\"a\"); return stream; } }")]
    [TestCase("private static FileStream Make => Create(1); private static FileStream Create(int n) { var stream = File.OpenRead(\"a\"); stream.Position = n; return stream; }")]
    public static void StaticPropertyCreatingOnEachRead(string property)
    {
        var code = """
            namespace N;

            using System.IO;

            public class C
            {
                private static FileStream Make => File.OpenRead("a");

                public void Declaration()
                {
                    using var stream = Make;
                }

                public void Statement()
                {
                    using (var stream = Make)
                    {
                    }
                }

                public void Expression()
                {
                    using (Make)
                    {
                    }
                }
            }
            """.AssertReplace("private static FileStream Make => File.OpenRead(\"a\");", property);

        RoslynAssert.Valid(Analyzer, code);
    }

    [TestCase("stream.Position = 1;")]
    public static void StaticPropertyCreatingInOtherFile(string statement)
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
                    using var stream = P;
                }
            }
            """;

        RoslynAssert.Valid(Analyzer, factory, code);
    }
}
