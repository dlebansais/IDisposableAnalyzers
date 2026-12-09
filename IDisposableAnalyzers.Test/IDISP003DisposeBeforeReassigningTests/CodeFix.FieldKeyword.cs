namespace IDisposableAnalyzers.Test.IDISP003DisposeBeforeReassigningTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class CodeFix
{
    [Test]
    public static void FieldKeywordReassignedInSetterWithCreated()
    {
        var before = """
            namespace N
            {
                using System;
                using System.IO;

                public sealed class C : IDisposable
                {
                    public Stream Stream
                    {
                        get => field;
                        private set => ↓field = File.OpenRead(string.Empty);
                    } = File.OpenRead(string.Empty);

                    public void Dispose()
                    {
                        this.Stream.Dispose();
                    }
                }
            }
            """;

        var after = """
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
                            field?.Dispose();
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
        RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
    }

    [TestCase("public Stream Stream { get => field; private set => field = value; } = File.OpenRead(string.Empty);")]
    [TestCase("public Stream Stream { get; private set; } = File.OpenRead(string.Empty);")]
    public static void FieldKeywordPropertyReassignedInMethod(string declaration)
    {
        var before = """
            namespace N
            {
                using System;
                using System.IO;

                public sealed class C : IDisposable
                {
                    public Stream Stream { get => field; private set => field = value; } = File.OpenRead(string.Empty);

                    public void M()
                    {
                        ↓this.Stream = File.OpenRead(string.Empty);
                    }

                    public void Dispose()
                    {
                        this.Stream.Dispose();
                    }
                }
            }
            """.AssertReplace("public Stream Stream { get => field; private set => field = value; } = File.OpenRead(string.Empty);", declaration);

        var after = """
            namespace N
            {
                using System;
                using System.IO;

                public sealed class C : IDisposable
                {
                    public Stream Stream { get => field; private set => field = value; } = File.OpenRead(string.Empty);

                    public void M()
                    {
                        this.Stream?.Dispose();
                        this.Stream = File.OpenRead(string.Empty);
                    }

                    public void Dispose()
                    {
                        this.Stream.Dispose();
                    }
                }
            }
            """.AssertReplace("public Stream Stream { get => field; private set => field = value; } = File.OpenRead(string.Empty);", declaration);
        RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
    }

    [Test]
    public static void PartialPropertyWithFieldKeywordReassignedInMethod()
    {
        var before = """
            namespace N
            {
                using System;
                using System.IO;

                public sealed partial class C : IDisposable
                {
                    public C()
                    {
                        this.Stream = File.OpenRead(string.Empty);
                    }

                    public partial Stream Stream { get; private set; }

                    public void M()
                    {
                        ↓this.Stream = File.OpenRead(string.Empty);
                    }

                    public void Dispose()
                    {
                        this.Stream.Dispose();
                    }
                }

                public sealed partial class C
                {
                    public partial Stream Stream { get => field; private set => field = value; }
                }
            }
            """;

        var after = """
            namespace N
            {
                using System;
                using System.IO;

                public sealed partial class C : IDisposable
                {
                    public C()
                    {
                        this.Stream = File.OpenRead(string.Empty);
                    }

                    public partial Stream Stream { get; private set; }

                    public void M()
                    {
                        this.Stream?.Dispose();
                        this.Stream = File.OpenRead(string.Empty);
                    }

                    public void Dispose()
                    {
                        this.Stream.Dispose();
                    }
                }

                public sealed partial class C
                {
                    public partial Stream Stream { get => field; private set => field = value; }
                }
            }
            """;
        RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
    }
}
