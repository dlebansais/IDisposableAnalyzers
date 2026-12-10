namespace IDisposableAnalyzers.Test.IDISP008DoNotMixInjectedAndCreatedForMemberTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid<T>
{
    internal static class ImplicitConversion
    {
        private const string Bar = """
            namespace N
            {
                using System;
                using System.IO;

                public sealed class Bar : IDisposable
                {
                    private readonly Stream stream;

                    public Bar(Stream stream)
                    {
                        this.stream = stream;
                    }

                    public Stream Stream => this.stream;

                    public static implicit operator Bar(Stream stream) => new Bar(stream);

                    public void Dispose()
                    {
                    }
                }
            }
            """;

        [TestCase("private readonly Bar bar;", "this.bar = stream;", "this.bar", "public void M() { }")]
        [TestCase("private readonly Bar bar;", "this.bar = stream;", "this.bar", "public C() { this.bar = new Bar(Stream.Null); }")]
        [TestCase("public Bar Bar { get; }", "this.Bar = stream;", "this.Bar", "public C() { this.Bar = new Bar(Stream.Null); }")]
        [TestCase("private Bar bar = new Bar(Stream.Null);", "this.bar.Dispose(); this.bar = stream;", "this.bar", "public void Set(Stream other) { this.bar.Dispose(); this.bar = other; }")]
        public static void ConversionOfInjected(string member, string assignment, string disposed, string other)
        {
            var code = """
                namespace N
                {
                    using System;
                    using System.IO;

                    public sealed class C : IDisposable
                    {
                        MEMBER

                        public C(Stream stream)
                        {
                            ASSIGNMENT
                        }

                        OTHER

                        public void Dispose()
                        {
                            DISPOSED.Dispose();
                        }
                    }
                }
                """.AssertReplace("MEMBER", member)
                   .AssertReplace("ASSIGNMENT", assignment)
                   .AssertReplace("OTHER", other)
                   .AssertReplace("DISPOSED", disposed);

            RoslynAssert.Valid(Analyzer, Bar, code);
        }
    }
}
