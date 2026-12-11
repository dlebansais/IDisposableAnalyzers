namespace IDisposableAnalyzers.Test.OwnershipTransferTests;

using System;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using NUnit.Framework;

internal static class AttributeTests
{
    private const string OwnerTypes = """
        namespace N
        {
            using System;
            using IDisposableAnalyzers;

            public sealed class A : IDisposable
            {
                public void Dispose() { }
            }

            public sealed class Overwrites : IDisposable
            {
                private A? content;

                [AcquireOwnership]
                public A? Content
                {
                    get => this.content;
                    set => this.content = value;
                }

                public void Dispose() => this.content?.Dispose();
            }

            public sealed class NeverDisposes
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
            }

            public sealed class Auto : IDisposable
            {
                [AcquireOwnership]
                public A? Content { get; set; }

                public void Dispose() => this.Content?.Dispose();
            }

            public sealed class Ctor : IDisposable
            {
                private readonly A a;

                public Ctor([AcquireOwnership] A a)
                {
                    this.a = a;
                }

                public void Dispose() { }
            }
        }

        """;

    private static readonly string[] SourceWithoutAttribute = ["IDISP007 20", "IDISP007 29", "IDISP007 47", "IDISP007 52", "IDISP001 86", "IDISP001 94"];
    private static readonly string[] LibraryWithoutAttribute = ["IDISP001 10", "IDISP001 17", "IDISP001 25"];
    private static readonly string[] DInitReplaces = ["IDISP003 27"];
    private static readonly string[] OwnerDiagnostics = ["IDISP003 19", "IDISP006 27", "IDISP002 51"];
    private static readonly string[] SetterConfigured = ["IDISP007 20", "IDISP007 29", "IDISP001 86", "IDISP001 94"];

    [Test]
    public static void WithoutAttribute()
    {
        var types = AttributeCode.Types.Replace("[AcquireOwnership] ", string.Empty, StringComparison.Ordinal)
                                       .Replace("[AcquireOwnership]", "// No attribute.", StringComparison.Ordinal);
        using var scope = Assert.EnterMultipleScope();
        Assert.That(Analysis.Diagnostics(types + AttributeCode.Attribute + AttributeCode.Callers, json: null), Is.EqualTo(SourceWithoutAttribute));
        Assert.That(Analysis.Diagnostics(AttributeCode.Callers, json: null, library: types + AttributeCode.Attribute), Is.EqualTo(LibraryWithoutAttribute));
    }

    [Test]
    public static void InTheProject()
    {
        // D.Init acquires ownership of its argument, so it must dispose the instance it replaces.
        Assert.That(Analysis.Diagnostics(AttributeCode.Types + AttributeCode.Attribute + AttributeCode.Callers, json: null), Is.EqualTo(DInitReplaces));
    }

    // The attribute is internal in the library, as the package adds it.
    [Test]
    public static void InALibrary()
    {
        Assert.That(Analysis.Diagnostics(AttributeCode.Callers, json: null, library: AttributeCode.Types + AttributeCode.Attribute), Is.Empty);
    }

    // The 4.x versions had a public attribute in the IDisposableAnalyzers.Attributes assembly; the project also has its own copy.
    [Test]
    public static void PublicAttributeOfTheFirstVersion()
    {
        var publicAttribute = AttributeCode.Attribute.Replace("internal sealed class", "public sealed class", StringComparison.Ordinal);
        Assert.That(Analysis.Diagnostics(AttributeCode.Attribute + AttributeCode.Callers, json: null, library: AttributeCode.Types + publicAttribute), Is.Empty);
    }

    [Test]
    public static void Owner()
    {
        Assert.That(Analysis.Diagnostics(OwnerTypes + AttributeCode.Attribute, json: null), Is.EqualTo(OwnerDiagnostics));
    }

    // A setter that acquires ownership disposes the value it replaces. Replacing an auto-property of another instance is not reported, with or without the attribute.
    [TestCase("Overwrites")]
    [TestCase("Auto")]
    public static void CallerReplacesProperty(string type)
    {
        var caller = $$"""
            namespace M
            {
                using System;
                using N;

                public static class Helper
                {
                    public static IDisposable Create()
                    {
                        var owner = new {{type}}();
                        owner.Content = new A();
                        owner.Content = new A();
                        return owner;
                    }
                }
            }
            """;
        Assert.That(Analysis.Diagnostics(caller, json: null, library: OwnerTypes + AttributeCode.Attribute), Is.Empty);
    }

    [TestCase("out", "IDISP027 9: The caller acquires ownership of the value of an out parameter: remove [AcquireOwnership].")]
    [TestCase("ref", "IDISP027 9: A ref parameter passes its value both ways: [AcquireOwnership] is ignored.")]
    public static void OutAndRefParameters(string modifier, string expected)
    {
        var code = $$"""
            namespace N
            {
                using System;
                using IDisposableAnalyzers;

                public static class C
                {
                    public static void M(
                        [AcquireOwnership] {{modifier}} IDisposable disposable)
                    {
                        disposable = new System.IO.MemoryStream();
                    }
                }
            }

            """;
        var diagnostics = Analysis.Diagnostics(code + AttributeCode.Attribute, json: null, messages: true);
        Assert.That(diagnostics.Where(x => x.StartsWith("IDISP027", StringComparison.Ordinal)), Is.EqualTo(new[] { expected }));
    }

    [Test]
    public static void RefReceiverOfExtensionBlock()
    {
        const string Code = """
            namespace N
            {
                using System;
                using IDisposableAnalyzers;

                public struct S : IDisposable
                {
                    public void Dispose() { }
                }

                public static class Ext
                {
                    extension(
                        [AcquireOwnership] ref S s)
                    {
                        public void Close() { }
                    }
                }
            }

            """;
        Assert.That(
            Analysis.Diagnostics(Code + AttributeCode.Attribute, json: null, messages: true),
            Is.EqualTo(["IDISP027 14: A ref parameter passes its value both ways: [AcquireOwnership] is ignored."]));
    }

    // The parameter of an indexer is in its accessors and in the calls, without a method that has it.
    [TestCase("[AcquireOwnership] ", new string[0], new string[0])]
    [TestCase("", new[] { "IDISP007 17" }, new[] { "IDISP001 9", "IDISP001 15" })]
    public static void IndexerParameter(string attribute, string[] expectedInTheProject, string[] expectedInTheCaller)
    {
        var library = $$"""
            namespace N
            {
                using System;
                using IDisposableAnalyzers;

                public sealed class A : IDisposable
                {
                    public void Dispose() { }
                }

                public sealed class Disposer
                {
                    public int this[{{attribute}}A a]
                    {
                        get
                        {
                            a.Dispose();
                            return 0;
                        }
                    }
                }
            }

            """;
        const string Caller = """
            namespace M
            {
                using N;

                public static class Helper
                {
                    public static int Get(Disposer disposer)
                    {
                        A a = new();
                        return disposer[a];
                    }

                    public static int? GetConditional(Disposer? disposer)
                    {
                        A a = new();
                        return disposer?[a];
                    }
                }
            }
            """;
        using var scope = Assert.EnterMultipleScope();
        Assert.That(Analysis.Diagnostics(library + AttributeCode.Attribute, json: null), Is.EqualTo(expectedInTheProject));
        Assert.That(Analysis.Diagnostics(Caller, json: null, library: library + AttributeCode.Attribute), Is.EqualTo(expectedInTheCaller));
    }

    // The constructor of a type that is not disposable acquires ownership like a method: there is no instance to dispose later.
    [Test]
    public static void ConstructorOfNonDisposableType()
    {
        const string Registry = """
            namespace N
            {
                using System;
                using IDisposableAnalyzers;

                public sealed class A : IDisposable
                {
                    public void Dispose() { }
                }

                public class Registry
                {
                    public Registry([AcquireOwnership] A a) => a.Dispose();

                    public void Use() { }
                }
            }

            """;
        const string Caller = """
            namespace M
            {
                using N;

                public sealed class Derived : Registry
                {
                    public Derived()
                        : base(new A())
                    {
                    }
                }

                public static class Helper
                {
                    public static void Local()
                    {
                        A a = new();
                        Registry registry = new(a);
                        registry.Use();
                    }

                    public static void Inline()
                    {
                        Registry registry = new(new A());
                        registry.Use();
                    }

                    public static void Discarded()
                    {
                        _ = new Registry(new A());
                    }
                }
            }
            """;
        var withoutAttribute = Registry.Replace("[AcquireOwnership] ", string.Empty, StringComparison.Ordinal);
        using var scope = Assert.EnterMultipleScope();
        Assert.That(Analysis.Diagnostics(Caller, json: null, library: withoutAttribute + AttributeCode.Attribute), Is.EqualTo(["IDISP004 8", "IDISP001 17", "IDISP004 24", "IDISP004 30"]));
        Assert.That(Analysis.Diagnostics(Caller, json: null, library: Registry + AttributeCode.Attribute), Is.Empty);
        Assert.That(Analysis.Diagnostics(Registry + AttributeCode.Attribute + Caller, json: null), Is.Empty);
    }

    // The receiver of an extension method that acquires ownership, called with ?. instead of a dot.
    [Test]
    public static void ConditionalAccessReceiver()
    {
        const string Library = """
            namespace N
            {
                using System;
                using IDisposableAnalyzers;

                public sealed class A : IDisposable
                {
                    public void Dispose() { }
                }

                public sealed class D : IDisposable
                {
                    private A? a;

                    public void Init([AcquireOwnership] A a)
                    {
                        this.a?.Dispose();
                        this.a = a;
                    }

                    public void Dispose() => this.a?.Dispose();
                }

                public static class Ext
                {
                    public static int MoveTo([AcquireOwnership] this A a, D d)
                    {
                        d.Init(a);
                        return 1;
                    }
                }
            }

            """;
        const string Caller = """
            namespace M
            {
                using System;
                using N;

                public static class Helper
                {
                    public static IDisposable Local(bool condition)
                    {
                        A? a = condition ? new A() : null;
                        D d = new();
                        a?.MoveTo(d);
                        return d;
                    }

                    public static IDisposable Chained(bool condition)
                    {
                        A? a = condition ? new A() : null;
                        D d = new();
                        _ = a?.MoveTo(d).ToString();
                        return d;
                    }

                    public static IDisposable Created()
                    {
                        D d = new();
                        new A()?.MoveTo(d);
                        return d;
                    }

                    public static string? OtherReceiver(bool condition)
                    {
                        A? a = condition ? new A() : null;
                        return a?.ToString();
                    }
                }
            }
            """;
        var withoutAttribute = Library.Replace("[AcquireOwnership] this", "this", StringComparison.Ordinal);
        using var scope = Assert.EnterMultipleScope();
        Assert.That(Analysis.Diagnostics(Caller, json: null, library: withoutAttribute + AttributeCode.Attribute), Is.EqualTo(["IDISP001 10", "IDISP001 18", "IDISP004 27", "IDISP001 33"]));
        Assert.That(Analysis.Diagnostics(Caller, json: null, library: Library + AttributeCode.Attribute), Is.EqualTo(["IDISP001 33"]));
        Assert.That(Analysis.Diagnostics(Library + AttributeCode.Attribute, json: null), Is.Empty);
    }

    // The attribute on the receiver parameter of an extension block applies to its methods, in every form of call.
    [Test]
    public static void ExtensionBlockReceiver()
    {
        const string Library = """
            namespace N
            {
                using System;
                using IDisposableAnalyzers;

                public sealed class A : IDisposable
                {
                    public void Dispose() { }
                }

                public sealed class D : IDisposable
                {
                    private A? a;

                    public void Init([AcquireOwnership] A a)
                    {
                        this.a?.Dispose();
                        this.a = a;
                    }

                    public void Dispose() => this.a?.Dispose();
                }

                public static class Ext
                {
                    extension([AcquireOwnership] A a)
                    {
                        public void MoveTo(D d) => d.Init(a);

                        public void Close() => a.Dispose();
                    }
                }
            }

            """;
        const string Caller = """
            namespace M
            {
                using System;
                using N;

                public static class Helper
                {
                    public static IDisposable Local()
                    {
                        A a = new();
                        D d = new();
                        a.MoveTo(d);
                        return d;
                    }

                    public static IDisposable ConditionalAccess(bool condition)
                    {
                        A? a = condition ? new A() : null;
                        D d = new();
                        a?.MoveTo(d);
                        return d;
                    }

                    public static void Created()
                    {
                        new A().Close();
                    }

                    public static IDisposable Static()
                    {
                        A a = new();
                        D d = new();
                        Ext.MoveTo(a, d);
                        return d;
                    }

                    public static void CreatedStatic()
                    {
                        Ext.Close(new A());
                    }
                }
            }
            """;
        var withoutAttribute = Library.Replace("extension([AcquireOwnership] ", "extension(", StringComparison.Ordinal);
        using var scope = Assert.EnterMultipleScope();
        Assert.That(Analysis.Diagnostics(Caller, json: null, library: withoutAttribute + AttributeCode.Attribute), Is.EqualTo(["IDISP001 10", "IDISP001 18", "IDISP004 26", "IDISP001 31", "IDISP004 39"]));
        Assert.That(Analysis.Diagnostics(withoutAttribute + AttributeCode.Attribute, json: null), Is.EqualTo(["IDISP007 30"]));
        Assert.That(Analysis.Diagnostics(Caller, json: null, library: Library + AttributeCode.Attribute), Is.Empty);
        Assert.That(Analysis.Diagnostics(Library + AttributeCode.Attribute + Caller, json: null), Is.Empty);
    }

    [Test]
    public static void SetterInTheConfiguration()
    {
        var types = AttributeCode.Types.Replace("[AcquireOwnership] ", string.Empty, StringComparison.Ordinal)
                                       .Replace("[AcquireOwnership]", "// No attribute.", StringComparison.Ordinal);
        var json = Code.Configuration("Project", "0|N.P.Content.set|P|N");
        Assert.That(Analysis.Diagnostics(types + AttributeCode.Attribute + AttributeCode.Callers, json), Is.EqualTo(SetterConfigured));
    }

    // The file is added to projects of any language version from C# 7.3, the first one of .NET Standard 2.0 projects.
    [Test]
    public static void AttributeCompilesWithCSharp73()
    {
        var compilation = CSharpCompilation.Create(
            "Old",
            [CSharpSyntaxTree.ParseText(AttributeCode.Attribute, new CSharpParseOptions(LanguageVersion.CSharp7_3))],
            Gu.Roslyn.Asserts.Settings.Default.MetadataReferences,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        Assert.That(compilation.GetDiagnostics().Select(x => x.ToString()), Is.Empty);
    }

    // The sample of documentation/OwnershipTransfer.md.
    [Test]
    public static void DocumentationSample()
    {
        const string Code = """
            namespace N
            {
                using System;
                using System.IO;
                using IDisposableAnalyzers;

                public sealed class Reader : IDisposable
                {
                    private readonly Stream stream;
                    private Stream? log;

                    public Reader([AcquireOwnership] Stream stream)
                    {
                        this.stream = stream;
                    }

                    [AcquireOwnership]
                    public Stream? Log
                    {
                        get => this.log;
                        set
                        {
                            this.log?.Dispose();
                            this.log = value;
                        }
                    }

                    public void Dispose()
                    {
                        this.stream.Dispose();
                        this.log?.Dispose();
                    }
                }

                public static class Caller
                {
                    public static Reader Open(string path)
                    {
                        var reader = new Reader(File.OpenRead(path));
                        reader.Log = File.Create(path + ".log");
                        reader.Log = File.Create(path + ".2.log");
                        return reader;
                    }
                }
            }

            """;
        Assert.That(Analysis.Diagnostics(Code + AttributeCode.Attribute, json: null), Is.Empty);
    }
}
