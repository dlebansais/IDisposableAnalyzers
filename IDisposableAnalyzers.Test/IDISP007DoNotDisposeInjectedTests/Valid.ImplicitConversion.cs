namespace IDisposableAnalyzers.Test.IDISP007DoNotDisposeInjectedTests;

using System.Linq;
using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid<T>
{
    private const string UsingConvertedCode = """
        namespace N;

        public static class C
        {
            private static readonly int Default = 5;

            public static int Declaration(int value)
            {
                using Number number = value;
                return number.Value;
            }

            public static int Statement(int value)
            {
                using (Number number = value)
                {
                    return number.Value;
                }
            }

            public static int StaticFields()
            {
                using Number first = int.MaxValue;
                using Number second = Default;
                return first.Value + second.Value;
            }

            public static int Call(int value)
            {
                Number number = value;
                var result = number.Value;
                number?.Dispose();
                return result;
            }
        }
        """;

    [TestCase("new(value)")]
    [TestCase("value == 0 ? Zero : new(value)")]
    [TestCase("Create(value)")]
    public static void UsingValueCreatedByImplicitConversion(string expression)
    {
        var number = """
            namespace N;

            using System;

            public sealed class Number : IDisposable
            {
                public static readonly Number Zero = new(0);

                public Number(int value)
                {
                    this.Value = value;
                }

                public int Value { get; }

                public static implicit operator Number(int value) => new(value);

                public static Number Create(int value) => new(value);

                public void Dispose()
                {
                }
            }
            """.AssertReplace("Number(int value) => new(value);", $"Number(int value) => {expression};");

        RoslynAssert.Valid(Analyzer, number, UsingConvertedCode);
    }

    [Test]
    public static void UsingDefaultStructReturnedByImplicitConversion()
    {
        var number = """
            namespace N;

            using System;

            public readonly struct Number : IDisposable
            {
                public int Value => 1;

                public static implicit operator Number(int value) => default;

                public void Dispose()
                {
                }
            }
            """;

        RoslynAssert.Valid(Analyzer, number, UsingConvertedCode.AssertReplace("number?.Dispose();", "((IDisposable)number).Dispose();").AssertReplace("namespace N;", "namespace N;\n\nusing System;"));
    }

    [Test]
    public static void UsingWrapperCreatedByImplicitConversionOfDisposable()
    {
        var wrapper = """
            namespace N;

            using System;
            using System.IO;

            public sealed class Wrapper : IDisposable
            {
                public Wrapper(Stream stream)
                {
                    this.Length = stream.Length;
                }

                public long Length { get; }

                public static implicit operator Wrapper(Stream stream) => new(stream);

                public void Dispose()
                {
                }
            }
            """;

        var code = """
            namespace N;

            using System.IO;

            public static class C
            {
                public static long M(Stream stream)
                {
                    using Wrapper wrapper = stream;
                    return wrapper.Length;
                }
            }
            """;

        RoslynAssert.Valid(Analyzer, wrapper, code);
    }

    [Test]
    public static void UsingValueCreatedByImplicitConversionOfReferencedAssembly()
    {
        var binary = BinaryReference.Compile("""
            namespace N;

            using System;

            public sealed class Number : IDisposable
            {
                public Number(int value)
                {
                    this.Value = value;
                }

                public int Value { get; }

                public static implicit operator Number(int value) => new(value);

                public void Dispose()
                {
                }
            }
            """);

        RoslynAssert.Valid(Analyzer, UsingConvertedCode, settings: Settings.Default.WithMetadataReferences(x => x.Append(binary)));
    }
}
