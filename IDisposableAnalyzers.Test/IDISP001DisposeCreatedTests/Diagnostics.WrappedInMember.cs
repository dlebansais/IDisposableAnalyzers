namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    internal static class WrappedInMember
    {
        private static readonly LocalDeclarationAnalyzer Analyzer = new();
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP001DisposeCreated);

        [TestCase("this.writer = new StreamWriter(stream, leaveOpen: true);")]
        [TestCase("this.notDisposed = new StreamWriter(stream);")]
        [TestCase("new StreamWriter(stream).Flush();")]
        public static void StreamNotOwnedByDisposedMember(string statement)
        {
            foreach (var type in new[] { "Wrapper", "Derived" })
            {
                StreamNotOwnedByDisposedMember(statement, type);
            }
        }

        private static void StreamNotOwnedByDisposedMember(string statement, string type)
        {
            var wrapper = """
                namespace N
                {
                    using System;
                    using System.IO;

                    public class Wrapper : IDisposable
                    {
                        private readonly StreamWriter writer = StreamWriter.Null;
                        private readonly StreamWriter notDisposed = StreamWriter.Null;

                        public Wrapper(Stream stream)
                        {
                            STATEMENT
                        }

                        public StreamWriter NotDisposed => this.notDisposed;

                        public void Dispose() => this.writer.Dispose();

                        private static StreamWriter Wrap(Stream stream) => new StreamWriter(stream);
                    }

                    public sealed class Derived : Wrapper
                    {
                        public Derived(Stream stream)
                            : base(stream)
                        {
                        }
                    }
                }
                """.AssertReplace("STATEMENT", statement);

            var code = """
                namespace N
                {
                    using System.IO;

                    public static class C
                    {
                        public static Wrapper Returned(string path)
                        {
                            ↓var stream = File.OpenRead(path);
                            return new TYPE(stream);
                        }
                    }
                }
                """.AssertReplace("TYPE", type);

            var local = """
                namespace N
                {
                    using System.IO;

                    public static class C
                    {
                        public static void Local(string path)
                        {
                            ↓var stream = File.OpenRead(path);
                            using var wrapper = new TYPE(stream);
                            wrapper.NotDisposed.Flush();
                        }
                    }
                }
                """.AssertReplace("TYPE", type);

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, wrapper, code);
            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, wrapper, local);
        }
    }
}
