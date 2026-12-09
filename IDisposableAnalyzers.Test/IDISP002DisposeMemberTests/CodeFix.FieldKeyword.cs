namespace IDisposableAnalyzers.Test.IDISP002DisposeMemberTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class CodeFix
{
    internal static class FieldKeyword
    {
        private static readonly FieldAndPropertyDeclarationAnalyzer Analyzer = new();
        private static readonly DisposeMemberFix Fix = new();
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP002DisposeMember);

        [TestCase("get => field;")]
        [TestCase("get { return field; }")]
        public static void PropertyInitializer(string getter)
        {
            var before = """
                namespace N
                {
                    using System;
                    using System.IO;

                    public sealed class C : IDisposable
                    {
                        ↓public Stream Stream { get => field; } = File.OpenRead(string.Empty);

                        public void Dispose()
                        {
                        }
                    }
                }
                """.AssertReplace("get => field;", getter);

            var after = """
                namespace N
                {
                    using System;
                    using System.IO;

                    public sealed class C : IDisposable
                    {
                        public Stream Stream { get => field; } = File.OpenRead(string.Empty);

                        public void Dispose()
                        {
                            this.Stream?.Dispose();
                        }
                    }
                }
                """.AssertReplace("get => field;", getter);
            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
        }

        [Test]
        public static void PropertyAssignedInConstructor()
        {
            var before = """
                namespace N
                {
                    using System;
                    using System.IO;

                    public sealed class C : IDisposable
                    {
                        public C()
                        {
                            this.Stream = File.OpenRead(string.Empty);
                        }

                        ↓public Stream Stream { get => field; private set => field = value; }

                        public void Dispose()
                        {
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
                        public C()
                        {
                            this.Stream = File.OpenRead(string.Empty);
                        }

                        public Stream Stream { get => field; private set => field = value; }

                        public void Dispose()
                        {
                            this.Stream?.Dispose();
                        }
                    }
                }
                """;
            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
        }

        [TestCase("public Stream Stream { get => field ??= File.OpenRead(string.Empty); }")]
        [TestCase("public Stream Stream => field ??= File.OpenRead(string.Empty);")]
        [TestCase("private Stream Stream => field ??= File.OpenRead(string.Empty);")]
        public static void LazyProperty(string declaration)
        {
            var before = """
                namespace N
                {
                    using System;
                    using System.IO;

                    public sealed class C : IDisposable
                    {
                        ↓public Stream Stream { get => field ??= File.OpenRead(string.Empty); }

                        public void Dispose()
                        {
                        }
                    }
                }
                """.AssertReplace("public Stream Stream { get => field ??= File.OpenRead(string.Empty); }", declaration);

            var after = """
                namespace N
                {
                    using System;
                    using System.IO;

                    public sealed class C : IDisposable
                    {
                        public Stream Stream { get => field ??= File.OpenRead(string.Empty); }

                        public void Dispose()
                        {
                            this.Stream?.Dispose();
                        }
                    }
                }
                """.AssertReplace("public Stream Stream { get => field ??= File.OpenRead(string.Empty); }", declaration);
            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
        }

        [Test]
        public static void PartialPropertyAssignedInConstructor()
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

                        ↓public partial Stream Stream { get; private set; }

                        public void Dispose()
                        {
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

                        public void Dispose()
                        {
                            this.Stream?.Dispose();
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

        [Test]
        public static void PartialLazyProperty()
        {
            var before = """
                namespace N
                {
                    using System;
                    using System.IO;

                    public sealed partial class C : IDisposable
                    {
                        ↓public partial Stream Stream { get; }

                        public void Dispose()
                        {
                        }
                    }

                    public sealed partial class C
                    {
                        public partial Stream Stream { get => field ??= File.OpenRead(string.Empty); }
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
                        public partial Stream Stream { get; }

                        public void Dispose()
                        {
                            this.Stream?.Dispose();
                        }
                    }

                    public sealed partial class C
                    {
                        public partial Stream Stream { get => field ??= File.OpenRead(string.Empty); }
                    }
                }
                """;
            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
        }
    }
}
