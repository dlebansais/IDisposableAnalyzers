namespace IDisposableAnalyzers.Test.IDISP003DisposeBeforeReassigningTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class CodeFix
{
    internal static class NestedAssignment
    {
        private const string Code = """
            namespace N;

            using System;
            using System.IO;

            public sealed class C : IDisposable
            {
                private Stream? stream;

                public object? M(bool b)
                {
                    return null;
                }

                public void Dispose() => this.stream?.Dispose();
            }
            """;

        [TestCase("var copy = ↓this.stream = File.OpenRead(string.Empty);\n        return copy;")]
        [TestCase("return (↓this.stream = File.OpenRead(string.Empty)).ReadByte();")]
        [TestCase("return (↓this.stream = File.OpenRead(string.Empty)) is { } copy ? copy : null;")]
        [TestCase("return new[] { ↓this.stream = File.OpenRead(string.Empty) };")]
        [TestCase("return $\"{↓this.stream = File.OpenRead(string.Empty)}\";")]
        [TestCase("return new { Value = ↓this.stream = File.OpenRead(string.Empty) };")]
        [TestCase("return new StreamReader(↓this.stream = File.OpenRead(string.Empty));")]
        [TestCase("using (var reader = new StreamReader(↓this.stream = File.OpenRead(string.Empty), leaveOpen: true))\n        {\n            return reader.Read();\n        }")]
        public static void InsertsBeforeStatement(string statement)
        {
            var before = Code.AssertReplace("return null;", statement);
            var after = Code.AssertReplace("return null;", $"this.stream?.Dispose();\n        {statement.Replace("↓", string.Empty, System.StringComparison.Ordinal)}");

            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
        }

        [TestCase("while ((↓this.stream = File.OpenRead(string.Empty)).Length > 0)\n        {\n        }\n\n        return null;")]
        [TestCase("return b ? (↓this.stream = File.OpenRead(string.Empty)) : null;")]
        [TestCase("return b && (↓this.stream = File.OpenRead(string.Empty)).Length > 0;")]
        [TestCase("return b switch { true => (↓this.stream = File.OpenRead(string.Empty)).Length, _ => 0 };")]
        public static void NoFixWhenConditional(string statement)
        {
            var code = Code.AssertReplace("return null;", statement);

            RoslynAssert.NoFix(Analyzer, Fix, ExpectedDiagnostic, code);
        }

        [Test]
        public static void ExpressionBodiedInitAccessor()
        {
            var before = """
                namespace N;

                using System;
                using System.IO;

                public sealed class C : IDisposable
                {
                    private Stream stream = File.OpenRead("a");

                    public string Name
                    {
                        get => string.Empty;
                        init => ↓this.stream = File.OpenRead(value);
                    }

                    public void Dispose() => this.stream.Dispose();
                }
                """;

            var after = """
                namespace N;

                using System;
                using System.IO;

                public sealed class C : IDisposable
                {
                    private Stream stream = File.OpenRead("a");

                    public string Name
                    {
                        get => string.Empty;
                        init
                        {
                            this.stream?.Dispose();
                            this.stream = File.OpenRead(value);
                        }
                    }

                    public void Dispose() => this.stream.Dispose();
                }
                """;

            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
        }

        [Test]
        public static void ExpressionBodiedIndexer()
        {
            var before = """
                namespace N;

                using System;
                using System.IO;

                public sealed class C : IDisposable
                {
                    private Stream stream = File.OpenRead("a");

                    public Stream this[int i] => ↓this.stream = File.OpenRead(string.Empty);

                    public void Dispose() => this.stream.Dispose();
                }
                """;

            var after = """
                namespace N;

                using System;
                using System.IO;

                public sealed class C : IDisposable
                {
                    private Stream stream = File.OpenRead("a");

                    public Stream this[int i]
                    {
                        get
                        {
                            this.stream?.Dispose();
                            return this.stream = File.OpenRead(string.Empty);
                        }
                    }

                    public void Dispose() => this.stream.Dispose();
                }
                """;

            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
        }
    }
}
