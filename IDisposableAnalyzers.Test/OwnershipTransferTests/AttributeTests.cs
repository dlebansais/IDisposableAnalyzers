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

    // A transfer declared on a member of an interface or on a virtual member is a contract: it also applies to the members that implement or override it.
    [TestCase("public interface I { void Take([AcquireOwnership] A a); }", "C : I", "public void Take(A a)")]
    [TestCase("public interface I { void Take([AcquireOwnership] A disposable); }", "C : I", "public void Take(A a)")]
    [TestCase("public interface I0 { void Take([AcquireOwnership] A a); } public interface I : I0 { }", "C : I", "public void Take(A a)")]
    [TestCase("public interface I<T> { void Take([AcquireOwnership] T value); }", "C : I<A>", "public void Take(A a)")]
    [TestCase("public interface I { static abstract void Take([AcquireOwnership] A a); }", "C : I", "public static void Take(A a)")]
    [TestCase("public abstract class B { public abstract void Take([AcquireOwnership] A a); }", "C : B", "public override void Take(A a)")]
    [TestCase("public class B { public virtual void Take([AcquireOwnership] A a) => a.Dispose(); }", "C : B", "public override void Take(A a)")]
    [TestCase("public abstract class B0 { public abstract void Take([AcquireOwnership] A a); } public abstract class B : B0 { public override void Take(A a) => a.Dispose(); }", "C : B", "public override void Take(A a)")]
    [TestCase("public abstract class B<T> { public abstract void Take([AcquireOwnership] T value); }", "C : B<A>", "public override void Take(A a)")]
    [TestCase("public interface I { void Take([AcquireOwnership] A a); } public abstract class B : I { public abstract void Take(A a); }", "C : B", "public override void Take(A a)")]
    [TestCase("public interface I { void Take([AcquireOwnership] A a); } public abstract class B { public abstract void Take(A a); }", "C : B, I", "public override void Take(A a)")]
    public static void ContractOfMethod(string contract, string declaration, string method)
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

                {{contract}}

                public sealed class {{declaration}}
                {
                    {{method}}
                    {
                        a.Dispose();
                    }
                }
            }

            """;
        var receiver = method.Contains("static", StringComparison.Ordinal) ? "C" : "c";
        var caller = $$"""
            namespace M
            {
                using N;

                public static class Helper
                {
                    public static void Local(C c)
                    {
                        A a = new();
                        {{receiver}}.Take(a);
                    }

                    public static void Created(C c)
                    {
                        {{receiver}}.Take(new A());
                    }
                }
            }
            """;
        var withoutAttribute = library.Replace("[AcquireOwnership] ", string.Empty, StringComparison.Ordinal);
        using var scope = Assert.EnterMultipleScope();
        Assert.That(Analysis.Diagnostics(caller, json: null, library: withoutAttribute + AttributeCode.Attribute), Is.EqualTo(["IDISP001 9", "IDISP004 15"]));
        Assert.That(Analysis.Diagnostics(withoutAttribute + AttributeCode.Attribute, json: null), Does.Contain("IDISP007 17"));
        Assert.That(Analysis.Diagnostics(caller, json: null, library: library + AttributeCode.Attribute), Is.Empty);
        Assert.That(Analysis.Diagnostics(library + AttributeCode.Attribute + caller, json: null), Is.Empty);
    }

    // Uses of a generic method and of a generic type: the contract is on their declaration.
    [Test]
    public static void ContractOfGenericMethodOfGenericType()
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

                public interface I<T>
                {
                    void Take<U>([AcquireOwnership] A a, T value, U other);
                }

                public abstract class B<T>
                {
                    public abstract void Put<U>([AcquireOwnership] A a, T value, U other);
                }

                public sealed class C<T> : B<T>, I<T>
                {
                    public void Take<U>(A a, T value, U other) => a.Dispose();

                    public override void Put<U>(A a, T value, U other) => a.Dispose();
                }
            }

            """;
        const string Caller = """
            namespace M
            {
                using N;

                public static class Helper
                {
                    public static void Interface(C<int> c)
                    {
                        A a = new();
                        c.Take(a, 1, string.Empty);
                    }

                    public static void Base(C<int> c)
                    {
                        A a = new();
                        c.Put(a, 1, string.Empty);
                    }
                }
            }
            """;
        var withoutAttribute = Library.Replace("[AcquireOwnership] ", string.Empty, StringComparison.Ordinal);
        using var scope = Assert.EnterMultipleScope();
        Assert.That(Analysis.Diagnostics(Caller, json: null, library: withoutAttribute + AttributeCode.Attribute), Is.EqualTo(["IDISP001 9", "IDISP001 15"]));
        Assert.That(Analysis.Diagnostics(Caller, json: null, library: Library + AttributeCode.Attribute), Is.Empty);
        Assert.That(Analysis.Diagnostics(Library + AttributeCode.Attribute + Caller, json: null), Is.Empty);
    }

    [TestCase("public void Init(A a)")]
    [TestCase("void I.Init(A a)")]
    public static void ContractOfMethodThatStores(string method)
    {
        var code = $$"""
            namespace N
            {
                using System;
                using IDisposableAnalyzers;

                public sealed class A : IDisposable
                {
                    public void Dispose() { }
                }

                public interface I { void Init([AcquireOwnership] A a); }

                public sealed class C : I, IDisposable
                {
                    private A a = new();

                    {{method}}
                    {
                        this.a.Dispose();
                        this.a = a;
                    }

                    public void Dispose() => this.a.Dispose();
                }
            }

            """;
        var withoutAttribute = code.Replace("[AcquireOwnership] ", string.Empty, StringComparison.Ordinal);
        using var scope = Assert.EnterMultipleScope();
        Assert.That(Analysis.Diagnostics(withoutAttribute + AttributeCode.Attribute, json: null), Is.EqualTo(["IDISP008 15"]));
        Assert.That(Analysis.Diagnostics(code + AttributeCode.Attribute, json: null), Is.Empty);
    }

    // The attribute on a property applies to the setter of the property that implements or overrides it, also when the property of the interface has no setter.
    [TestCase("public interface I { [AcquireOwnership] A? Content { get; set; } }", "class C : I", "public A? Content { get; set; }")]
    [TestCase("public interface I { [AcquireOwnership] A? Content { get; } }", "class C : I", "public A? Content { get; set; }")]
    [TestCase("public interface I { [AcquireOwnership] A? Content { get; init; } }", "record C : I", "public A? Content { get; init; }")]
    [TestCase("public interface I<T> { [AcquireOwnership] T? Content { get; set; } }", "class C : I<A>", "public A? Content { get; set; }")]
    [TestCase("public abstract class B { [AcquireOwnership] public abstract A? Content { get; set; } }", "class C : B", "public override A? Content { get; set; }")]
    [TestCase("public abstract record B { [AcquireOwnership] public abstract A? Content { get; init; } }", "record C : B", "public override A? Content { get; init; }")]
    public static void ContractOfProperty(string contract, string declaration, string property)
    {
        var code = $$"""
            namespace N
            {
                using System;
                using IDisposableAnalyzers;

                public sealed class A : IDisposable
                {
                    public void Dispose() { }
                }

                {{contract}}

                public sealed {{declaration}}, IDisposable
                {
                    {{property}}

                    public void Dispose() => this.Content?.Dispose();
                }
            }

            """;
        var withoutAttribute = code.Replace("[AcquireOwnership] ", string.Empty, StringComparison.Ordinal);
        using var scope = Assert.EnterMultipleScope();
        Assert.That(Analysis.Diagnostics(withoutAttribute + AttributeCode.Attribute, json: null), Is.EqualTo(["IDISP007 17"]));
        Assert.That(Analysis.Diagnostics(code + AttributeCode.Attribute, json: null), Is.Empty);
    }

    [TestCase("public A? Content")]
    [TestCase("A? I.Content")]
    public static void ContractOfSetter(string property)
    {
        var code = $$"""
            namespace N
            {
                using System;
                using IDisposableAnalyzers;

                public sealed class A : IDisposable
                {
                    public void Dispose() { }
                }

                public interface I { [AcquireOwnership] A? Content { get; set; } }

                public sealed class C : I, IDisposable
                {
                    private A? content;

                    {{property}}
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
        var withoutAttribute = code.Replace("[AcquireOwnership] ", string.Empty, StringComparison.Ordinal);
        using var scope = Assert.EnterMultipleScope();
        Assert.That(Analysis.Diagnostics(withoutAttribute + AttributeCode.Attribute, json: null), Is.EqualTo(["IDISP007 22", "IDISP007 27"]));
        Assert.That(Analysis.Diagnostics(code + AttributeCode.Attribute, json: null), Is.Empty);
    }

    [TestCase("public interface I { int this[[AcquireOwnership] A a] { get; } }", "C : I", "public int this[A a]")]
    [TestCase("public abstract class B { public abstract int this[[AcquireOwnership] A a] { get; } }", "C : B", "public override int this[A a]")]
    public static void ContractOfIndexer(string contract, string declaration, string indexer)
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

                {{contract}}

                public sealed class {{declaration}}
                {
                    {{indexer}}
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
                    public static int Get(C c)
                    {
                        A a = new();
                        return c[a];
                    }
                }
            }
            """;
        var withoutAttribute = library.Replace("[AcquireOwnership] ", string.Empty, StringComparison.Ordinal);
        using var scope = Assert.EnterMultipleScope();
        Assert.That(Analysis.Diagnostics(withoutAttribute + AttributeCode.Attribute, json: null), Is.EqualTo(["IDISP007 19"]));
        Assert.That(Analysis.Diagnostics(Caller, json: null, library: withoutAttribute + AttributeCode.Attribute), Is.EqualTo(["IDISP001 9"]));
        Assert.That(Analysis.Diagnostics(library + AttributeCode.Attribute, json: null), Is.Empty);
        Assert.That(Analysis.Diagnostics(Caller, json: null, library: library + AttributeCode.Attribute), Is.Empty);
    }

    // The contract goes from the interface or base type to the implementation or override, not the other way, and not to another member with the same name.
    [TestCase("I", "public interface I { void Take(A a); }", "C : I", "public void Take([AcquireOwnership] A a)")]
    [TestCase("B", "public class B { public virtual void Take(A a) { } }", "C : B", "public override void Take([AcquireOwnership] A a)")]
    [TestCase("C", "public interface I { void Take([AcquireOwnership] A a, int i); }", "C : I", "public void Take(A a, int i) { } public void Take(A a)")]
    [TestCase("C", "public interface I { void Take([AcquireOwnership] A a); }", "C : I", "void I.Take(A a) { } public void Take(A a)")]
    [TestCase("C", "public class B { public virtual void Take([AcquireOwnership] A a) { } }", "C : B", "public new void Take(A a)")]
    public static void ContractDoesNotApply(string type, string contract, string declaration, string method)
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

                {{contract}}

                public sealed class {{declaration}}
                {
                    {{method}} { }
                }
            }

            """;
        var caller = $$"""
            namespace M
            {
                using N;

                public static class Helper
                {
                    public static void Run({{type}} value)
                    {
                        A a = new();
                        value.Take(a);
                    }
                }
            }
            """;
        Assert.That(Analysis.Diagnostics(caller, json: null, library: library + AttributeCode.Attribute), Is.EqualTo(["IDISP001 9"]));
    }

    // The base type does not know the interface that only the derived type declares: its method does not have the contract, and the attribute on its own parameter gives it.
    [TestCase("", "I", false)]
    [TestCase("", "C", true)]
    [TestCase("", "B", true)]
    [TestCase("[AcquireOwnership] ", "I", false)]
    [TestCase("[AcquireOwnership] ", "C", false)]
    [TestCase("[AcquireOwnership] ", "B", false)]
    public static void ContractOfInterfaceDeclaredOnlyByTheDerivedType(string attribute, string type, bool isReported)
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

                public interface I
                {
                    void Take([AcquireOwnership] A a);
                }

                public class B
                {
                    public void Take({{attribute}}A a) { }
                }

                public sealed class C : B, I
                {
                }
            }

            """;
        var caller = $$"""
            namespace M
            {
                using N;

                public static class Helper
                {
                    public static void Run({{type}} value)
                    {
                        A a = new();
                        value.Take(a);
                    }
                }
            }
            """;
        string[] expected = isReported ? ["IDISP001 9"] : [];
        Assert.That(Analysis.Diagnostics(caller, json: null, library: library + AttributeCode.Attribute), Is.EqualTo(expected));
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

    // The compiler stores the value of an acquiring auto-property: it is checked like a declared backing field.
    [TestCase("class P : IDisposable", "public A? Content { get; set; }", "public void Dispose() => this.Content?.Dispose();", new string[0])]
    [TestCase("class P : IDisposable", "public A? Content { get; set; }", "public void Dispose() { }", new[] { "IDISP002 13" })]
    [TestCase("class P : IDisposable", "public A? Content { get; init; }", "public void Dispose() { }", new[] { "IDISP002 13" })]
    [TestCase("class P : IDisposable", "public A? Content { get; set; } = new();", "public void Dispose() => this.Content?.Dispose();", new string[0])]
    [TestCase("class P : IDisposable", "public A? Content { get; set; } = new();", "public void Dispose() { }", new[] { "IDISP002 13" })]
    [TestCase("class P : IDisposable", "public (A, int) Content { get; set; }", "public void Dispose() => this.Content.Item1.Dispose();", new string[0])]
    [TestCase("class P : IDisposable", "public (A, int) Content { get; set; }", "public void Dispose() { }", new[] { "IDISP002 13" })]
    [TestCase("class P", "public A? Content { get; set; }", "", new[] { "IDISP006 13" })]
    [TestCase("class P", "public A? Content { get; set { field?.Dispose(); field = value; } }", "", new[] { "IDISP006 13" })]
    [TestCase("class P", "public (A, int) Content { get; set; }", "", new[] { "IDISP006 13" })]
    [TestCase("class P", "public int Content { get; set; }", "", new string[0])]
    [TestCase("class P", "public A? Content { get; }", "", new string[0])]
    [TestCase("class P", "public static A? Content { get; set; }", "", new string[0])]
    [TestCase("class P", "public A? Content { get => null; set => value?.Dispose(); }", "", new string[0])]
    public static void AutoProperty(string declaration, string property, string dispose, string[] expected)
    {
        var code = $$"""
            namespace N
            {
                using System;
                using IDisposableAnalyzers;

                public sealed class A : IDisposable
                {
                    public void Dispose() { }
                }

                public sealed {{declaration}}
                {
                    [AcquireOwnership] {{property}}

                    {{dispose}}
                }
            }

            """;
        Assert.That(Analysis.Diagnostics(code + AttributeCode.Attribute, json: null), Is.EqualTo(expected));
    }

    // An abstract property and a property of an interface store nothing: the property that implements or overrides them does.
    [TestCase("public interface I { [AcquireOwnership] A? Content { get; set; } }", "I", "public A? Content { get; set; }")]
    [TestCase("public interface I<T> { [AcquireOwnership] T? Content { get; set; } }", "I<A>", "public A? Content { get; set; }")]
    [TestCase("public abstract class B { [AcquireOwnership] public abstract A? Content { get; set; } }", "B", "public override A? Content { get; set; }")]
    public static void ContractOfAutoProperty(string contract, string baseType, string property)
    {
        var code = $$"""
            namespace N
            {
                using System;
                using IDisposableAnalyzers;

                public sealed class A : IDisposable
                {
                    public void Dispose() { }
                }

                {{contract}}

                public sealed class NotDisposable : {{baseType}}
                {
                    {{property}}
                }

                public sealed class NeverDisposes : {{baseType}}, IDisposable
                {
                    {{property}}

                    public void Dispose() { }
                }
            }

            """;
        Assert.That(Analysis.Diagnostics(code + AttributeCode.Attribute, json: null), Is.EqualTo(["IDISP006 15", "IDISP002 20"]));
    }

    // The defining part of a partial property is reported, also when the implementing part uses the field keyword.
    [Test]
    public static void PartialPropertyWithFieldKeyword()
    {
        const string Code = """
            namespace N
            {
                using System;
                using IDisposableAnalyzers;

                public sealed class A : IDisposable
                {
                    public void Dispose() { }
                }

                public sealed partial class P
                {
                    [AcquireOwnership]
                    public partial A? Content { get; set; }
                }

                public sealed partial class P
                {
                    public partial A? Content
                    {
                        get;
                        set
                        {
                            field?.Dispose();
                            field = value;
                        }
                    }
                }
            }

            """;
        Assert.That(Analysis.Diagnostics(Code + AttributeCode.Attribute, json: null), Is.EqualTo(["IDISP006 13"]));
    }

    // The type that assigns its own acquiring auto-property again replaces a value it may have received.
    [TestCase("public P() => this.Content = new A();", new string[0])]
    [TestCase("public void M() => this.Content = null;", new[] { "IDISP003 16" })]
    [TestCase("public void M() => this.Content = new A();", new[] { "IDISP003 16" })]
    [TestCase("public void M([AcquireOwnership] A a) => Content = a;", new[] { "IDISP003 16" })]
    [TestCase("public void M() { this.Content?.Dispose(); this.Content = new A(); }", new string[0])]
    [TestCase("public void M() { if (this.Content is null) { this.Content = new A(); } }", new string[0])]
    public static void AutoPropertyReplacedByItsType(string member, string[] expected)
    {
        var code = $$"""
            namespace N
            {
                using System;
                using IDisposableAnalyzers;

                public sealed class A : IDisposable
                {
                    public void Dispose() { }
                }

                public sealed class P : IDisposable
                {
                    [AcquireOwnership]
                    public A? Content { get; set; }

                    {{member}}

                    public void Dispose() => this.Content?.Dispose();
                }
            }

            """;
        Assert.That(Analysis.Diagnostics(code + AttributeCode.Attribute, json: null), Is.EqualTo(expected));
    }

    // The property that a positional parameter of a record initializes acquires ownership like the parameter, whether the compiler or the record declares it.
    [TestCase("sealed record R([AcquireOwnership] A A)", "", new[] { "IDISP007 17" })]
    [TestCase("record struct R([AcquireOwnership] A A)", "", new[] { "IDISP007 17" })]
    [TestCase("readonly record struct R([AcquireOwnership] A A)", "", new[] { "IDISP007 17" })]
    [TestCase("sealed record R([AcquireOwnership] A A)", "public A A { get; } = A;", new[] { "IDISP007 17" })]
    [TestCase("sealed record R([AcquireOwnership] A A)", "public A A { get; init; } = A;", new[] { "IDISP007 17" })]
    [TestCase("sealed record R([AcquireOwnership] A A)", "public A A { get; init; } = A ?? throw new ArgumentNullException(nameof(A));", new[] { "IDISP007 17" })]
    public static void PositionalRecordParameter(string declaration, string property, string[] expectedWithoutAttribute)
    {
        var code = $$"""
            namespace N
            {
                using System;
                using IDisposableAnalyzers;

                public sealed class A : IDisposable
                {
                    public void Dispose() { }
                }

                public {{declaration}} : IDisposable
                {
                    {{property}}

                    public void Dispose()
                    {
                        this.A.Dispose();
                    }
                }

                public static class U
                {
                    public static IDisposable M() => new R(new A());
                }
            }

            """;
        var withoutAttribute = code.Replace("[AcquireOwnership] ", string.Empty, StringComparison.Ordinal);
        using var scope = Assert.EnterMultipleScope();
        Assert.That(Analysis.Diagnostics(withoutAttribute + AttributeCode.Attribute, json: null), Is.EqualTo(expectedWithoutAttribute));
        Assert.That(Analysis.Diagnostics(code + AttributeCode.Attribute, json: null), Is.Empty);
    }

    // Another positional parameter, and a property that the parameter does not initialize, do not acquire ownership.
    [TestCase("([AcquireOwnership] A A, A B)", "", "this.A.Dispose(); this.B.Dispose();", new[] { "IDISP007 17" })]
    [TestCase("([AcquireOwnership] A A)", "public A A { get; init; } = new A();", "this.A.Dispose();", new[] { "IDISP008 13" })]
    public static void PropertyNotInitializedByAcquiringParameter(string parameters, string property, string dispose, string[] expected)
    {
        var code = $$"""
            namespace N
            {
                using System;
                using IDisposableAnalyzers;

                public sealed class A : IDisposable
                {
                    public void Dispose() { }
                }

                public sealed record R{{parameters}} : IDisposable
                {
                    {{property}}

                    public void Dispose()
                    {
                        {{dispose}}
                    }
                }
            }

            """;
        Assert.That(Analysis.Diagnostics(code + AttributeCode.Attribute, json: null), Is.EqualTo(expected));
    }

    // A primary constructor parameter that a member uses, and the property the compiler declares for a positional parameter, hold the value like a field.
    [TestCase("sealed class P([AcquireOwnership] A a)", "public A Get() => a;", new[] { "IDISP006 11" })]
    [TestCase("sealed class P([AcquireOwnership] A a)", "public A Get() { return a; }", new[] { "IDISP006 11" })]
    [TestCase("struct P([AcquireOwnership] A a)", "public A Get() => a;", new[] { "IDISP006 11" })]
    [TestCase("sealed class P([AcquireOwnership] A a) : IDisposable", "public A Get() => a; public void Dispose() { }", new[] { "IDISP002 11" })]
    [TestCase("sealed class P([AcquireOwnership] A a) : IDisposable", "public A Get() => a; public void Dispose() => a.Dispose();", new string[0])]
    [TestCase("sealed class P([AcquireOwnership] A a) : IAsyncDisposable", "public A Get() => a; public System.Threading.Tasks.ValueTask DisposeAsync() => default;", new[] { "IDISP002 11" })]
    [TestCase("sealed record P([AcquireOwnership] A A)", "", new[] { "IDISP006 11" })]
    [TestCase("sealed record P([property: AcquireOwnership] A A)", "", new[] { "IDISP006 11" })]
    [TestCase("sealed record P([AcquireOwnership] (A, int) A)", "", new[] { "IDISP006 11" })]
    [TestCase("sealed record P([AcquireOwnership] A A) : IDisposable", "public void Dispose() { }", new[] { "IDISP002 11" })]
    [TestCase("sealed record P([AcquireOwnership] A A) : IDisposable", "public void Dispose() => this.A.Dispose();", new string[0])]
    [TestCase("sealed class P(A a)", "public A Get() => a;", new string[0])]
    [TestCase("sealed record P(A A)", "", new string[0])]
    [TestCase("sealed class P([AcquireOwnership] string a)", "public string Get() => a;", new string[0])]
    public static void PrimaryConstructorParameter(string declaration, string members, string[] expected)
    {
        var code = $$"""
            namespace N
            {
                using System;
                using IDisposableAnalyzers;

                public sealed class A : IDisposable
                {
                    public void Dispose() { }
                }

                public {{declaration}}
                {
                    {{members}}
                }
            }

            """;
        Assert.That(Analysis.Diagnostics(code + AttributeCode.Attribute, json: null), Is.EqualTo(expected));
    }

    // Nothing captures the parameter, or the base type or another member owns its value.
    [TestCase("class P([AcquireOwnership] A a) : Base(a)", "", new string[0])]
    [TestCase("class P([AcquireOwnership] A a) : Base(a)", "public int M() => a.GetHashCode();", new string[0])]
    [TestCase("record P([AcquireOwnership] A A) : RecordBase(A)", "", new string[0])]
    [TestCase("class P([AcquireOwnership] A a)", "public int Code { get; } = a.GetHashCode();", new string[0])]
    [TestCase("class P([AcquireOwnership] A a)", "public string Name() => nameof(a);", new string[0])]
    [TestCase("class P([AcquireOwnership] A a)", "private readonly A field = a; public A Get() => a;", new[] { "IDISP006 23" })]
    [TestCase("class P([AcquireOwnership] A a) : IDisposable", "private readonly A field = a; public A Get() => a; public void Dispose() => this.field.Dispose();", new string[0])]
    public static void PrimaryConstructorParameterHandedOver(string declaration, string members, string[] expected)
    {
        var code = $$"""
            namespace N
            {
                using System;
                using IDisposableAnalyzers;

                public sealed class A : IDisposable
                {
                    public void Dispose() { }
                }

                public abstract class Base([AcquireOwnership] A a) : IDisposable
                {
                    public void Dispose() => a.Dispose();
                }

                public abstract record RecordBase([AcquireOwnership] A Owned) : IDisposable
                {
                    public void Dispose() => this.Owned.Dispose();
                }

                public sealed {{declaration}}
                {
                    {{members}}
                }
            }

            """;
        Assert.That(Analysis.Diagnostics(code + AttributeCode.Attribute, json: null), Is.EqualTo(expected));
    }

    // The parameter is declared in one part of a partial type and used in another.
    [Test]
    public static void PrimaryConstructorParameterOfPartialType()
    {
        const string Code = """
            namespace N
            {
                using System;
                using IDisposableAnalyzers;

                public sealed class A : IDisposable
                {
                    public void Dispose() { }
                }

                public sealed partial class P([AcquireOwnership] A a)
                {
                }

                public sealed partial class P
                {
                    public A Get() => a;
                }
            }

            """;
        Assert.That(Analysis.Diagnostics(Code + AttributeCode.Attribute, json: null), Is.EqualTo(["IDISP006 11"]));
    }

    // The value that an acquiring parameter receives is lost when the parameter is assigned again, like the initializer of a local.
    [TestCase("[AcquireOwnership] A? a", "a = new A(); a.Dispose();", new[] { "IDISP003 15" })]
    [TestCase("[AcquireOwnership] A? a", "a = null;", new[] { "IDISP003 15" })]
    [TestCase("[AcquireOwnership] A? a", "Create(out a); a.Dispose();", new[] { "IDISP003 15" })]
    [TestCase("[AcquireOwnership] this A a", "a = new A(); a.Dispose();", new[] { "IDISP003 15" })]
    [TestCase("[AcquireOwnership] A? a", "a?.Dispose(); a = new A(); a.Dispose();", new string[0])]
    [TestCase("[AcquireOwnership] A? a", "a?.Dispose(); Create(out a); a.Dispose();", new string[0])]
    [TestCase("[AcquireOwnership] A? a", "if (a is null) { a = new A(); } a.Dispose();", new string[0])]
    [TestCase("[AcquireOwnership] A? a", "a = a ?? new A(); a.Dispose();", new string[0])]
    [TestCase("[AcquireOwnership] A? a", "Take(a); a = null;", new string[0])]
    [TestCase("[AcquireOwnership] A? a", "a = Forward(a);", new string[0])]
    [TestCase("[AcquireOwnership] A? a", "Use(a); a = null;", new[] { "IDISP003 15" })]
    [TestCase("A? a", "a = new A(); a.Dispose();", new string[0])]
    public static void ParameterReassigned(string parameter, string statements, string[] expected)
    {
        var code = $$"""
            namespace N
            {
                using System;
                using IDisposableAnalyzers;

                public sealed class A : IDisposable
                {
                    public void Dispose() { }
                }

                public static class U
                {
                    public static void M({{parameter}})
                    {
                        {{statements}}
                    }

                    private static void Create(out A a) => a = new A();

                    private static extern void Take([AcquireOwnership] A? x);

                    private static extern A? Forward([AcquireOwnership] A? x);

                    private static extern void Use(A? x);
                }
            }

            """;
        Assert.That(Analysis.Diagnostics(code + AttributeCode.Attribute, json: null), Is.EqualTo(expected));
    }

    // A captured parameter of a primary constructor is replaced like a field.
    [TestCase("a = new A();", new[] { "IDISP003 15" })]
    [TestCase("a.Dispose(); a = new A();", new string[0])]
    [TestCase("this.Clear(); a = new A();", new string[0])]
    public static void PrimaryConstructorParameterReassigned(string statements, string[] expected)
    {
        var code = $$"""
            namespace N
            {
                using System;
                using IDisposableAnalyzers;

                public sealed class A : IDisposable
                {
                    public void Dispose() { }
                }

                public sealed class P([AcquireOwnership] A a) : IDisposable
                {
                    public void Reset()
                    {
                        {{statements}}
                    }

                    public void Dispose() => this.Clear();

                    private void Clear() => a.Dispose();
                }
            }

            """;
        Assert.That(Analysis.Diagnostics(code + AttributeCode.Attribute, json: null), Is.EqualTo(expected));
    }

    // Like a local that was assigned a created value, a parameter that acquires ownership is not used after it is disposed.
    [TestCase("[AcquireOwnership] A a", "a.Dispose(); Console.WriteLine(a);", new[] { "IDISP016 15" })]
    [TestCase("[AcquireOwnership] A? a", "a?.Dispose(); Console.WriteLine(a);", new[] { "IDISP016 15" })]
    [TestCase("[AcquireOwnership] this A a", "a.Dispose(); Console.WriteLine(a);", new[] { "IDISP016 15" })]
    [TestCase("[AcquireOwnership] A a", "a.Dispose(); Use(); void Use() => Console.WriteLine(a);", new[] { "IDISP016 15" })]
    [TestCase("[AcquireOwnership] A a", "Console.WriteLine(a); a.Dispose(); Console.WriteLine(nameof(a));", new string[0])]
    [TestCase("[AcquireOwnership] A a", "a.Dispose(); a = new A(); Console.WriteLine(a); a.Dispose();", new string[0])]
    [TestCase("[AcquireOwnership] A a, bool isEmpty", "if (isEmpty) { a.Dispose(); return; } Console.WriteLine(a); a.Dispose();", new string[0])]
    [TestCase("A a", "a.Dispose(); Console.WriteLine(a);", new[] { "IDISP007 15" })]
    public static void ParameterUsedAfterDispose(string parameters, string statements, string[] expected)
    {
        var code = $$"""
            namespace N
            {
                using System;
                using IDisposableAnalyzers;

                public sealed class A : IDisposable
                {
                    public void Dispose() { }
                }

                public static class U
                {
                    public static void M({{parameters}})
                    {
                        {{statements}}
                    }
                }
            }

            """;
        Assert.That(Analysis.Diagnostics(code + AttributeCode.Attribute, json: null), Is.EqualTo(expected));
    }

    // The receiver of an extension block, the value of a setter and the parameter of an indexer are followed in the member that disposes them, not in the others.
    [Test]
    public static void ParameterOfSeveralMembersUsedAfterDispose()
    {
        const string Code = """
            namespace N
            {
                using System;
                using IDisposableAnalyzers;

                public sealed class A : IDisposable
                {
                    public void Dispose() { }
                }

                public static class Ext
                {
                    extension([AcquireOwnership] A a)
                    {
                        public void Close()
                        {
                            a.Dispose();
                            Console.WriteLine(a);
                        }

                        public void Print()
                        {
                            Console.WriteLine(a);
                            a.Dispose();
                        }
                    }
                }

                public sealed class P
                {
                    [AcquireOwnership]
                    public A? Content
                    {
                        get => null;
                        set
                        {
                            value?.Dispose();
                            Console.WriteLine(value);
                        }
                    }

                    public string this[[AcquireOwnership] A a]
                    {
                        get
                        {
                            a.Dispose();
                            return $"{a}";
                        }

                        set
                        {
                            Console.WriteLine(a);
                            a.Dispose();
                        }
                    }
                }

                public sealed class Captured([AcquireOwnership] A a) : IDisposable
                {
                    public void Print() => Console.WriteLine(a);

                    public void Dispose() => a.Dispose();
                }
            }

            """;
        Assert.That(Analysis.Diagnostics(Code + AttributeCode.Attribute, json: null), Is.EqualTo(["IDISP016 17", "IDISP016 37", "IDISP016 46"]));
    }
}
