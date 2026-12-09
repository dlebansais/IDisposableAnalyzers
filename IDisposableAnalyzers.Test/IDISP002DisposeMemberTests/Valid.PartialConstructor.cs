namespace IDisposableAnalyzers.Test.IDISP002DisposeMemberTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid
{
    [TestCase("public partial C(string fileName);", "public partial C(string fileName)")]
    [TestCase("public int N() => 1;", "public C(string fileName)")]
    public static void FieldAssignedInConstructorInOtherPartAndDisposed(string definingDeclaration, string constructorSignature)
    {
        var code = """
            namespace N
            {
                using System;
                using System.IO;

                public sealed partial class C : IDisposable
                {
                    private readonly Stream stream;

                    public int N() => 1;

                    public int M() => this.stream.ReadByte();

                    public void Dispose() => this.stream.Dispose();
                }

                public sealed partial class C
                {
                    public C(string fileName)
                    {
                        this.stream = File.OpenRead(fileName);
                    }
                }
            }
            """.AssertReplace("public C(string fileName)", constructorSignature)
               .AssertReplace("public int N() => 1;", definingDeclaration);
        RoslynAssert.Valid(Analyzer, code);
    }

    [TestCase("public partial C(Stream stream);", "public partial C(Stream stream)")]
    [TestCase("public int N() => 1;", "public C(Stream stream)")]
    public static void FieldInjectedInConstructorInOtherPart(string definingDeclaration, string constructorSignature)
    {
        var code = """
            namespace N
            {
                using System.IO;

                public sealed partial class C
                {
                    private readonly Stream stream;

                    public int N() => 1;

                    public int M() => this.stream.ReadByte();
                }

                public sealed partial class C
                {
                    public C(Stream stream)
                    {
                        this.stream = stream;
                    }
                }
            }
            """.AssertReplace("public C(Stream stream)", constructorSignature)
               .AssertReplace("public int N() => 1;", definingDeclaration);
        RoslynAssert.Valid(Analyzer, code);
    }
}
