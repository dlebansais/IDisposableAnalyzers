namespace IDisposableAnalyzers.Test.IDISP002DisposeMemberTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class CodeFix
{
    internal static class PartialConstructor
    {
        private static readonly FieldAndPropertyDeclarationAnalyzer Analyzer = new();
        private static readonly DisposeMemberFix Fix = new();
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP002DisposeMember);

        [Test]
        public static void FieldAssignedInPartialConstructor()
        {
            var before = """
                namespace N
                {
                    using System;
                    using System.IO;

                    public sealed partial class C : IDisposable
                    {
                        ↓private readonly Stream stream;

                        public partial C(string fileName);

                        public int M() => this.stream.ReadByte();

                        public void Dispose()
                        {
                        }
                    }

                    public sealed partial class C
                    {
                        public partial C(string fileName)
                        {
                            this.stream = File.OpenRead(fileName);
                        }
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
                        private readonly Stream stream;

                        public partial C(string fileName);

                        public int M() => this.stream.ReadByte();

                        public void Dispose()
                        {
                            this.stream?.Dispose();
                        }
                    }

                    public sealed partial class C
                    {
                        public partial C(string fileName)
                        {
                            this.stream = File.OpenRead(fileName);
                        }
                    }
                }
                """;
            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
        }

        [Test]
        public static void FieldAssignedInConstructorInOtherPart()
        {
            var before = """
                namespace N
                {
                    using System;
                    using System.IO;

                    public sealed partial class C : IDisposable
                    {
                        ↓private readonly Stream stream;

                        public int M() => this.stream.ReadByte();

                        public void Dispose()
                        {
                        }
                    }

                    public sealed partial class C
                    {
                        public C(string fileName)
                        {
                            this.stream = File.OpenRead(fileName);
                        }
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
                        private readonly Stream stream;

                        public int M() => this.stream.ReadByte();

                        public void Dispose()
                        {
                            this.stream?.Dispose();
                        }
                    }

                    public sealed partial class C
                    {
                        public C(string fileName)
                        {
                            this.stream = File.OpenRead(fileName);
                        }
                    }
                }
                """;
            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
        }

        [Test]
        public static void FieldAssignedInPartialConstructorInSamePart()
        {
            var before = """
                namespace N
                {
                    using System;
                    using System.IO;

                    public sealed partial class C : IDisposable
                    {
                        ↓private readonly Stream stream;

                        public partial C(string fileName);

                        public partial C(string fileName)
                        {
                            this.stream = File.OpenRead(fileName);
                        }

                        public int M() => this.stream.ReadByte();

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

                    public sealed partial class C : IDisposable
                    {
                        private readonly Stream stream;

                        public partial C(string fileName);

                        public partial C(string fileName)
                        {
                            this.stream = File.OpenRead(fileName);
                        }

                        public int M() => this.stream.ReadByte();

                        public void Dispose()
                        {
                            this.stream?.Dispose();
                        }
                    }
                }
                """;
            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
        }
    }
}
