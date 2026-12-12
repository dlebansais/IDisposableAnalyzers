namespace IDisposableAnalyzers.Test.IDISP003DisposeBeforeReassigningTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class CodeFix
{
    // The dispose call goes before the whole statement, which must not read the disposed value.
    internal static class ReadsPreviousValue
    {
        private const string Code = """
            namespace N;

            using System;
            using System.IO;
            using System.IO.Compression;
            using System.Threading;

            public sealed class C : IDisposable
            {
                private FileStream? stream;

                public object? M(string path, C other)
                {
                    this.stream ??= File.OpenRead(path);
                    STATEMENT
                    return null;
                }

                public void Dispose() => this.stream?.Dispose();

                public static Type[] Types => [typeof(GZipStream), typeof(Interlocked)];

                private static int Use(string name, Stream stream) => name.Length + stream.ReadByte();

                private static bool TryOpen(string path, out FileStream result)
                {
                    result = File.OpenRead(path);
                    return true;
                }
            }
            """;

        [TestCase("↓this.stream = File.OpenRead(this.stream.Name);")]
        [TestCase("↓this.stream = File.OpenRead(stream.Name);")]
        [TestCase("Use(this.stream.Name, ↓this.stream = File.OpenRead(path));")]
        [TestCase("Func<FileStream> open = () => ↓this.stream = File.OpenRead(this.stream.Name);")]
        public static void NoFixForAssignment(string statement)
        {
            var code = Code.AssertReplace("STATEMENT", statement);

            RoslynAssert.NoFix(Analyzer, Fix, ExpectedDiagnostic, code);
        }

        [Test]
        public static void NoFixForLocalLeftOpen()
        {
            var code = Code.AssertReplace("STATEMENT", "Stream local = File.OpenRead(path); ↓local = new GZipStream(local, CompressionMode.Decompress, leaveOpen: true); local.Dispose();");

            RoslynAssert.NoFix(Analyzer, Fix, ExpectedDiagnostic, code);
        }

        [TestCase("TryOpen(this.stream.Name, out ↓this.stream);")]
        [TestCase("Interlocked.Exchange(ref ↓this.stream, File.OpenRead(this.stream.Name));")]
        public static void NoFixForArgument(string statement)
        {
            var code = Code.AssertReplace("STATEMENT", statement.Replace("out ↓", "↓out ", System.StringComparison.Ordinal).Replace("ref ↓", "↓ref ", System.StringComparison.Ordinal));

            RoslynAssert.NoFix(new ArgumentAnalyzer(), Fix, ExpectedDiagnostic, code);
        }

        // A read after the assignment, of the same member of another instance, or in nameof does not use the disposed value.
        [TestCase("Use(path, ↓this.stream = File.OpenRead(path)).Equals(this.stream.Length);")]
        [TestCase("↓this.stream = File.OpenRead(other.stream!.Name);")]
        [TestCase("↓this.stream = File.OpenRead(nameof(this.stream));")]
        public static void DisposesBeforeStatement(string statement)
        {
            var before = Code.AssertReplace("STATEMENT", statement);
            var after = Code.AssertReplace("STATEMENT", $"this.stream?.Dispose();\n        {statement.Replace("↓", string.Empty, System.StringComparison.Ordinal)}");

            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
        }
    }
}
