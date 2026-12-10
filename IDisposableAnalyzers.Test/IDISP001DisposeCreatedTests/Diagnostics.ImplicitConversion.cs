namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    internal static class ImplicitConversion
    {
        private static readonly LocalDeclarationAnalyzer Analyzer = new();
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP001DisposeCreated);

        [TestCase("Handle h = 5;")]
        [TestCase("Handle h = i;")]
        [TestCase("Handle h = b ? 1 : 2;")]
        public static void ImplicitConversionCreates(string statement)
        {
            var code = """
                namespace N;

                using System;

                public sealed class Handle : IDisposable
                {
                    public static implicit operator Handle(int value) => new Handle();

                    public void Dispose()
                    {
                    }
                }

                public static class C
                {
                    public static void M(int i, bool b)
                    {
                        ↓Handle h = 5;
                    }
                }
                """.AssertReplace("Handle h = 5;", statement);

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }

        [Test]
        public static void CreationConvertedToNonDisposable()
        {
            var code = """
                namespace N;

                using System;

                public sealed class Foo : IDisposable
                {
                    public string Name { get; } = string.Empty;

                    public static implicit operator Bar(Foo foo) => new Bar(foo.Name);

                    public void Dispose()
                    {
                    }
                }

                public sealed class Bar
                {
                    public Bar(string name)
                    {
                        this.Name = name;
                    }

                    public string Name { get; }
                }

                public static class C
                {
                    public static string M()
                    {
                        ↓Bar b = new Foo();
                        return b.Name;
                    }
                }
                """;

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }

        [Test]
        public static void CreationConvertedToNonDisposableWrapper()
        {
            var code = """
                namespace N;

                using System.IO;

                public readonly struct Result<T>
                {
                    public Result(T value)
                    {
                        this.Value = value;
                    }

                    public T Value { get; }

                    public static implicit operator Result<T>(T value) => new(value);
                }

                public static class C
                {
                    public static long M(string path)
                    {
                        ↓Result<Stream> r = File.OpenRead(path);
                        return r.Value.Length;
                    }
                }
                """;

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }
    }
}
