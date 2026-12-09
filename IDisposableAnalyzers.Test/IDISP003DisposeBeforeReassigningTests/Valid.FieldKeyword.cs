namespace IDisposableAnalyzers.Test.IDISP003DisposeBeforeReassigningTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid<T>
{
    [TestCase("field?.Dispose();")]
    [TestCase("this.Stream?.Dispose();")]
    [TestCase("if (field is not null) { field.Dispose(); }")]
    public static void FieldKeywordSetterDisposesPrevious(string dispose)
    {
        var code = """
            namespace N
            {
                using System;
                using System.IO;

                public sealed class C : IDisposable
                {
                    public Stream? Stream
                    {
                        get => field;
                        private set
                        {
                            field?.Dispose();
                            field = value;
                        }
                    }

                    public void M()
                    {
                        this.Stream = File.OpenRead(string.Empty);
                    }

                    public void Dispose()
                    {
                        this.Stream?.Dispose();
                    }
                }
            }
            """.AssertReplace("field?.Dispose();", dispose);
        RoslynAssert.Valid(Analyzer, code);
    }

    [Test]
    public static void FieldKeywordDisposedBeforeReassigningInSetter()
    {
        var code = """
            namespace N
            {
                using System;
                using System.IO;

                public sealed class C : IDisposable
                {
                    public Stream Stream
                    {
                        get => field;
                        private set
                        {
                            field.Dispose();
                            field = File.OpenRead(string.Empty);
                        }
                    } = File.OpenRead(string.Empty);

                    public void Dispose()
                    {
                        this.Stream.Dispose();
                    }
                }
            }
            """;
        RoslynAssert.Valid(Analyzer, code);
    }
}
