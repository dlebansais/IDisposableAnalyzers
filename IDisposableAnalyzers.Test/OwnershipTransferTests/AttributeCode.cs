namespace IDisposableAnalyzers.Test.OwnershipTransferTests;

using System.IO;
using Gu.Roslyn.Asserts;

// Types that acquire ownership through the attribute, and code that hands them disposables.
internal static class AttributeCode
{
    internal const string Types = """
        namespace N
        {
            using System;
            using IDisposableAnalyzers;

            public sealed class A : IDisposable
            {
                public void Dispose() { }
            }

            public sealed class B : IDisposable
            {
                private readonly A a;

                public B([AcquireOwnership] A a)
                {
                    this.a = a;
                }

                public void Dispose() => this.a.Dispose();
            }

            public sealed class D : IDisposable
            {
                private A? a;

                public void Init([AcquireOwnership] A a) => this.a = a;

                public void Dispose() => this.a?.Dispose();
            }

            public static class Ext
            {
                public static void MoveTo([AcquireOwnership] this A a, D d) => d.Init(a);
            }

            public sealed class P : IDisposable
            {
                private A? content;

                [AcquireOwnership]
                public A? Content
                {
                    get => this.content;
                    set
                    {
                        this.content?.Dispose();
                        this.content = value;
                    }
                }

                public void Dispose() => this.content?.Dispose();
            }
        }

        """;

    internal const string Callers = """
        namespace M
        {
            using System;
            using N;

            public static class Helper
            {
                public static IDisposable CreateB()
                {
                    A a = new();
                    B b = new(a);
                    return b;
                }

                public static IDisposable CreateD()
                {
                    A a = new();
                    D d = new();
                    d.Init(a);
                    return d;
                }

                public static IDisposable CreateDExt()
                {
                    A a = new();
                    D d = new();
                    a.MoveTo(d);
                    return d;
                }

                public static IDisposable CreateP()
                {
                    P p = new();
                    p.Content = new A();
                    return p;
                }

                public static IDisposable CreatePInitializer()
                {
                    return new P { Content = new A() };
                }
            }
        }
        """;

    // The source file the package adds to projects.
    internal static string Attribute => File.ReadAllText(Path.Combine(SolutionFile.Find("IDisposableAnalyzers.sln").DirectoryName ?? string.Empty, "IDisposableAnalyzers.Package", "Attributes", "AcquireOwnershipAttribute.cs"));
}
