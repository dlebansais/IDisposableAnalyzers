namespace IDisposableAnalyzers.Test.OwnershipTransferTests;

using NUnit.Framework;

internal static class ConfigurationFileTests
{
    private const string B = "0|N.B.B(N.A)|B|N";
    private const string DInit = "0|N.D.Init(N.A)|D|N";
    private const string CallInitReduced = "0|N.D.CallInit(N.A)|Ext|N";
    private const string CallInitDeclared = "1|N.Ext.CallInit(N.D, N.A)|Ext|N";
    private const string G = "0|N.G<T>.G(N.A, T)|G|N";

    private static readonly string[] SourceWithoutConfiguration = ["IDISP007 19", "IDISP007 28", "IDISP007 46", "IDISP001 65", "IDISP001 73"];
    private static readonly string[] DInitReplaces = ["IDISP003 26"];
    private static readonly string[] SourceWithB = ["IDISP007 28", "IDISP007 46", "IDISP001 65", "IDISP001 73"];
    private static readonly string[] LibraryWithoutConfiguration = ["IDISP001 10", "IDISP001 17", "IDISP001 25", "IDISP001 33"];
    private static readonly string[] LibraryWithB = ["IDISP001 17", "IDISP001 25", "IDISP001 33"];

    [Test]
    public static void WithoutConfiguration()
    {
        using var scope = Assert.EnterMultipleScope();
        Assert.That(Analysis.Diagnostics(Code.Types + Code.Callers, json: null), Is.EqualTo(SourceWithoutConfiguration));
        Assert.That(Analysis.Diagnostics(Code.Callers, json: null, library: Code.Types), Is.EqualTo(LibraryWithoutConfiguration));
    }

    [Test]
    public static void InTheProject()
    {
        // D.Init acquires ownership of its argument, so it must dispose the instance it replaces.
        var json = Code.Configuration("Project", B, DInit, CallInitDeclared, G);
        Assert.That(Analysis.Diagnostics(Code.Types + Code.Callers, json), Is.EqualTo(DInitReplaces));
    }

    [Test]
    public static void InALibrary()
    {
        var json = Code.Configuration("Library", B, DInit, CallInitReduced, G);
        Assert.That(Analysis.Diagnostics(Code.Callers, json, library: Code.Types), Is.Empty);
    }

    [TestCase(B, new[] { "IDISP001 17", "IDISP001 25", "IDISP001 33" })]
    [TestCase(DInit, new[] { "IDISP001 10", "IDISP001 25", "IDISP001 33" })]
    [TestCase(CallInitReduced, new[] { "IDISP001 10", "IDISP001 17", "IDISP001 33" })]
    [TestCase(CallInitDeclared, new[] { "IDISP001 10", "IDISP001 17", "IDISP001 33" })]
    [TestCase(G, new[] { "IDISP001 10", "IDISP001 17", "IDISP001 25" })]
    [TestCase("0|N.G<T>.G(N.A,T)|G|N", new[] { "IDISP001 10", "IDISP001 17", "IDISP001 25" })]
    [TestCase("0|N.B.B(N.A)|B|Root.N", new[] { "IDISP001 17", "IDISP001 25", "IDISP001 33" })]
    [TestCase("0|N.B.B(N.A)|C|N", new[] { "IDISP001 10", "IDISP001 17", "IDISP001 25", "IDISP001 33" })]
    [TestCase("1|N.B.B(N.A)|B|N", new[] { "IDISP001 10", "IDISP001 17", "IDISP001 25", "IDISP001 33" })]
    [TestCase("0|N.B.B(N.B)|B|N", new[] { "IDISP001 10", "IDISP001 17", "IDISP001 25", "IDISP001 33" })]
    [TestCase("0|N.B.B(N.A)|B|M", new[] { "IDISP001 10", "IDISP001 17", "IDISP001 25", "IDISP001 33" })]
    public static void OneEntry(string entry, string[] expected)
    {
        Assert.That(Analysis.Diagnostics(Code.Callers, Code.Configuration("Library", entry), library: Code.Types), Is.EqualTo(expected));
    }

    [Test]
    public static void InTheCallee()
    {
        var json = Code.Configuration("Project", B);
        Assert.That(Analysis.Diagnostics(Code.Types + Code.Callers, json), Is.EqualTo(SourceWithB));
    }

    [TestCase("Library")]
    [TestCase("Lib")]
    [TestCase("")]
    public static void AssemblyStartsWithConfiguredValue(string assembly)
    {
        Assert.That(Analysis.Diagnostics(Code.Callers, Code.Configuration(assembly, B), library: Code.Types), Is.EqualTo(LibraryWithB));
    }

    [Test]
    public static void WrongAssemblyIsReportedAndApplied()
    {
        var json = Code.Configuration("Wrong", B);
        var expected = new[]
        {
            "IDISP001 17",
            "IDISP001 25",
            "IDISP001 33",
            "IDISP027 IDisposableAnalyzers.json(8): 'N.B.B(N.A)' is in 'Library', which does not start with 'Wrong'. The entry is applied anyway.",
        };
        Assert.That(Analysis.Diagnostics(Code.Callers, json, library: Code.Types), Is.EqualTo(expected));
    }

    [Test]
    public static void MissingParameterIsTheFirstOne()
    {
        const string Entry = """
                {
                  "symbol": "N.B.B(N.A)",
                  "type": "B",
                  "namespace": "N",
                  "assembly": "Library"
                }
            """;
        Assert.That(Analysis.Diagnostics(Code.Callers, Code.Configuration(Entry), library: Code.Types), Is.EqualTo(LibraryWithB));
    }

    // The format documented by the first version of the feature, with the debug_file_path setting that is now ignored.
    [Test]
    public static void FirstVersionFormat()
    {
        const string DebugFilePath = "C:/Projects/test.txt";
        const string Json = $$"""
            {
              "debug_file_path" :  "{{DebugFilePath}}",
              "ownership_transfer_options": [
                {
                  "parameter": 0,
                  "symbol": "N.B.B(N.A)",
                  "type": "B",
                  "namespace": "N",
                  "assembly": "Library"
                },
                {
                  "parameter": 0,
                  "symbol": "N.D.CallInit(N.A)",
                  "type": "Ext",
                  "namespace": "N",
                  "assembly": "Library"
                }
              ]
            }
            """;
        Assert.That(Analysis.Diagnostics(Code.Callers, Json, library: Code.Types), Is.EqualTo(new[] { LibraryWithB[0], LibraryWithB[2] }));
    }

    [Test]
    public static void CommentsAndTrailingCommas()
    {
        const string Comma = ",";
        const string Json = $$"""
            // Ownership transfers of the project.
            {
              /* The constructor of B disposes its argument. */
              "ownership_transfer_options": [
                {
                  "parameter": 0,
                  "symbol": "N.B.B(N.A)",
                  "type": "B",
                  "namespace": "N",
                  "assembly": "Library"{{Comma}}
                }{{Comma}}
              ]{{Comma}}
            }
            """;
        Assert.That(Analysis.Diagnostics(Code.Callers, Json, library: Code.Types), Is.EqualTo(LibraryWithB));
    }

    [Test]
    public static void LeadingByteOrderMark()
    {
        var json = $"\uFEFF{Code.Configuration("Library", B)}";
        Assert.That(Analysis.Diagnostics(Code.Callers, json, library: Code.Types), Is.EqualTo(LibraryWithB));
    }

    [TestCase("\r")]
    [TestCase("\n")]
    [TestCase("\r\n")]
    public static void LineCommentEndsAtLineBreak(string lineBreak)
    {
        var json = $"// Ownership transfers of the project.{lineBreak}{Code.Configuration("Library", B)}";
        Assert.That(Analysis.Diagnostics(Code.Callers, json, library: Code.Types), Is.EqualTo(LibraryWithB));
    }

    [TestCase("C:/Project/IDisposableAnalyzers.json")]
    [TestCase("C:/Project/Settings/idisposableanalyzers.JSON")]
    public static void FileName(string path)
    {
        Assert.That(Analysis.Diagnostics(Code.Callers, Code.Configuration("Library", B), library: Code.Types, configurationPath: path), Is.EqualTo(LibraryWithB));
    }

    [Test]
    public static void OtherFileName()
    {
        Assert.That(Analysis.Diagnostics(Code.Callers, Code.Configuration("Library", B), library: Code.Types, configurationPath: "C:/Project/IDisposableAnalyzer.json"), Is.EqualTo(LibraryWithoutConfiguration));
    }

    [TestCase("0|N2.H.H(N.A?, int?)|H|N2", true)]
    [TestCase("0|N2.H.H(N.A, int?)|H|N2", true)]
    [TestCase("0|N2.H.H(N.A, int)|H|N2", false)]
    public static void NullableAnnotations(string entry, bool isTransferred)
    {
        const string Library = """
            namespace N2
            {
                using System;
                using N;

                public sealed class H : IDisposable
                {
                    private readonly A? a;

                    public H(A? a, int? value)
                    {
                        this.a = a;
                        _ = value;
                    }

                    public void Dispose() => this.a?.Dispose();
                }
            }
            """;
        const string Caller = """
            namespace M
            {
                using System;
                using N;
                using N2;

                public static class Helper
                {
                    public static IDisposable CreateH()
                    {
                        A a = new();
                        H h = new(a, 1);
                        return h;
                    }
                }
            }
            """;
        var expected = isTransferred ? [] : new[] { "IDISP001 11" };
        Assert.That(Analysis.Diagnostics(Caller, Code.Configuration("Library", entry), library: Code.Types + Library), Is.EqualTo(expected));
    }

    // The receiver of an extension method that acquires ownership, called with a dot or with ?.
    [Test]
    public static void ReceiverOfExtensionMethod()
    {
        const string Entry = "0|N.Mover.MoveTo(N.A, N.D)|Mover|N";
        const string Library = """
            namespace N
            {
                public static class Mover
                {
                    public static void MoveTo(this A a, D d) => d.Init(a);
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
                    public static IDisposable Dot()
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
                }
            }
            """;
        using var scope = Assert.EnterMultipleScope();
        Assert.That(Analysis.Diagnostics(Caller, json: null, library: Code.Types + Library), Is.EqualTo(["IDISP001 10", "IDISP001 18"]));
        Assert.That(Analysis.Diagnostics(Caller, Code.Configuration("Library", Entry), library: Code.Types + Library), Is.Empty);
    }

    // A method of an extension block has the forms of an extension method: as declared, with its receiver, or as called on the receiver.
    [TestCase("1|N.Ext.Init(N.D, N.A)|Ext|N", new[] { "IDISP001 26", "IDISP004 34", "IDISP001 39", "IDISP001 45" })]
    [TestCase("0|N.D.Init(N.A)|Ext|N", new[] { "IDISP001 26", "IDISP004 34", "IDISP001 39", "IDISP001 45" })]
    [TestCase("1|N.Ext.Init<T, U>(N.G<T>, N.A, U)|Ext|N", new[] { "IDISP001 10", "IDISP001 18", "IDISP004 34", "IDISP001 39", "IDISP001 45" })]
    [TestCase("0|N.G<T>.Init<T, U>(N.A, U)|Ext|N", new[] { "IDISP001 10", "IDISP001 18", "IDISP004 34", "IDISP001 39", "IDISP001 45" })]
    [TestCase("0|N.Ext.Close(N.A)|Ext|N", new[] { "IDISP001 10", "IDISP001 18", "IDISP001 26", "IDISP001 45" })]
    [TestCase("0|N.Ext.Create(N.A)|Ext|N", new[] { "IDISP001 10", "IDISP001 18", "IDISP001 26", "IDISP004 34", "IDISP001 39" })]
    [TestCase("0|N.Ext.Init(N.D, N.A)|Ext|N", new[] { "IDISP001 10", "IDISP001 18", "IDISP001 26", "IDISP004 34", "IDISP001 39", "IDISP001 45" })]
    public static void ExtensionBlockMethod(string entry, string[] expected)
    {
        const string Library = """
            namespace N
            {
                using System;

                public sealed class A : IDisposable
                {
                    public void Dispose() { }
                }

                public sealed class D
                {
                }

                public sealed class G<T>
                {
                }

                public static class Ext
                {
                    extension(D d)
                    {
                        public void Init(A a) { }

                        public static int Create(A a) => 1;
                    }

                    extension<T>(G<T> g)
                    {
                        public void Init<U>(A a, U value) { }
                    }

                    extension(A a)
                    {
                        public void Close() { }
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
                    public static void Method()
                    {
                        D d = new();
                        A a = new();
                        d.Init(a);
                        d?.Init(a);
                    }

                    public static void StaticForm()
                    {
                        D d = new();
                        A a = new();
                        Ext.Init(d, a);
                    }

                    public static void Generic()
                    {
                        G<int> g = new();

                        A a = new();
                        g.Init(a, string.Empty);
                        Ext.Init(g, a, string.Empty);
                    }

                    public static void Receiver()
                    {
                        // The receiver is the first parameter of the form as declared.
                        new A().Close();
                    }

                    public static void StaticReceiver()
                    {
                        A a = new();
                        Ext.Close(a);
                    }

                    public static int StaticMethod()
                    {
                        A a = new();
                        return D.Create(a);
                    }
                }
            }
            """;
        Assert.That(Analysis.Diagnostics(Caller, Code.Configuration("Library", entry), library: Library), Is.EqualTo(expected));
    }

    // The receiver parameter is shared by the methods of the block, but an entry names one of them.
    [Test]
    public static void ExtensionBlockReceiverInTheCallee()
    {
        const string Source = """
            namespace N
            {
                using System;

                public sealed class A : IDisposable
                {
                    public void Dispose() { }
                }

                public static class Ext
                {
                    extension(A a)
                    {
                        public void Close()
                        {
                            a.Dispose();
                        }

                        public void Abort() => a.Dispose();

                        public void Detach() { }

                        public int Value
                        {
                            get
                            {
                                a.Dispose();
                                return 1;
                            }
                        }
                    }
                }

                public static class Helper
                {
                    public static void Method() => new A().Close();

                    public static void StaticForm()
                    {
                        A a = new();
                        Ext.Detach(a);
                    }

                    public static void OtherMethod()
                    {
                        A a = new();
                        a.Abort();
                    }
                }
            }
            """;
        using var scope = Assert.EnterMultipleScope();
        Assert.That(Analysis.Diagnostics(Source, json: null), Is.EqualTo(["IDISP007 16", "IDISP007 19", "IDISP007 27", "IDISP004 36", "IDISP001 40", "IDISP001 46"]));
        Assert.That(Analysis.Diagnostics(Source, Code.Configuration("Project", "0|N.Ext.Close(N.A)|Ext|N", "0|N.Ext.Detach(N.A)|Ext|N")), Is.EqualTo(["IDISP007 19", "IDISP007 27", "IDISP001 46"]));
    }

    // The value of a setter of an extension block: the entry names the static method that implements it.
    [Test]
    public static void ExtensionBlockSetter()
    {
        const string Source = """
            namespace N
            {
                using System;

                public sealed class A : IDisposable
                {
                    public void Dispose() { }
                }

                public sealed class D
                {
                }

                public static class Ext
                {
                    extension(D d)
                    {
                        public A Content
                        {
                            set => value.Dispose();
                        }
                    }
                }
            }
            """;
        using var scope = Assert.EnterMultipleScope();
        Assert.That(Analysis.Diagnostics(Source, json: null), Is.EqualTo(["IDISP007 20"]));
        Assert.That(Analysis.Diagnostics(Source, Code.Configuration("Project", "1|N.Ext.set_Content(N.D, N.A)|Ext|N")), Is.Empty);
    }

    // An entry for a member of an interface or a virtual member also applies to the members that implement or override it, but not the other way.
    [TestCase("0|N.IHolder.Take(N.A)|IHolder|N", new[] { "IDISP001 15", "IDISP001 21", "IDISP001 27" })]
    [TestCase("0|N.IHolder<T>.Put(T)|IHolder|N", new[] { "IDISP001 9", "IDISP001 21", "IDISP001 27" })]
    [TestCase("0|N.IHolder.this[N.A]|IHolder|N", new[] { "IDISP001 9", "IDISP001 15", "IDISP001 27" })]
    [TestCase("0|N.Base.Take(N.A)|Base|N", new[] { "IDISP001 9", "IDISP001 15", "IDISP001 21" })]
    [TestCase("0|N.MostDerived.Take(N.A)|MostDerived|N", new[] { "IDISP001 9", "IDISP001 15", "IDISP001 21", "IDISP001 27" })]
    public static void Contract(string entry, string[] expected)
    {
        const string Library = """
            namespace N
            {
                using System;

                public sealed class A : IDisposable
                {
                    public void Dispose() { }
                }

                public interface IHolder
                {
                    int this[A a] { get; }

                    void Take(A a);
                }

                public interface IHolder<T>
                {
                    void Put(T value);
                }

                public sealed class Holder : IHolder, IHolder<A>
                {
                    public int this[A a] => 0;

                    public void Take(A a) { }

                    public void Put(A value) { }
                }

                public class Base
                {
                    public virtual void Take(A a) { }
                }

                public class Derived : Base
                {
                    public override void Take(A a) { }
                }

                public class MostDerived : Derived
                {
                    public override void Take(A a) { }
                }
            }
            """;
        const string Caller = """
            namespace M
            {
                using N;

                public static class Helper
                {
                    public static void Interface(Holder holder)
                    {
                        A a = new();
                        holder.Take(a);
                    }

                    public static void GenericInterface(Holder holder)
                    {
                        A a = new();
                        holder.Put(a);
                    }

                    public static int Indexer(Holder holder)
                    {
                        A a = new();
                        return holder[a];
                    }

                    public static void Override(Derived derived)
                    {
                        A a = new();
                        derived.Take(a);
                    }
                }
            }
            """;
        Assert.That(Analysis.Diagnostics(Caller, Code.Configuration("Library", entry), library: Library), Is.EqualTo(expected));
    }

    [Test]
    public static void ContractInTheCallee()
    {
        const string Source = """
            namespace N
            {
                using System;

                public sealed class A : IDisposable
                {
                    public void Dispose() { }
                }

                public interface IHolder
                {
                    A? Content { get; set; }

                    void Take(A a);
                }

                public sealed class Holder : IHolder, IDisposable
                {
                    public A? Content { get; set; }

                    public void Take(A a) => a.Dispose();

                    public void Dispose() => this.Content?.Dispose();
                }
            }
            """;
        using var scope = Assert.EnterMultipleScope();
        Assert.That(Analysis.Diagnostics(Source, json: null), Is.EqualTo(["IDISP007 21", "IDISP007 23"]));
        Assert.That(Analysis.Diagnostics(Source, Code.Configuration("Project", "0|N.IHolder.Content.set|IHolder|N", "0|N.IHolder.Take(N.A)|IHolder|N")), Is.Empty);
    }

    // An indexer has no method: the entry names the indexer, for the caller and in its accessors.
    [Test]
    public static void IndexerParameter()
    {
        const string Entry = "0|N2.Cache.this[N.A]|Cache|N2";
        const string Library = """
            namespace N2
            {
                using N;

                public sealed class Cache
                {
                    public int this[A a] => 0;
                }
            }
            """;
        const string Caller = """
            namespace M
            {
                using N;
                using N2;

                public static class Helper
                {
                    public static int Get(Cache cache)
                    {
                        A a = new();
                        return cache[a];
                    }

                    public static int? GetConditional(Cache? cache)
                    {
                        A a = new();
                        return cache?[a];
                    }
                }
            }
            """;
        const string Callee = """
            namespace N2
            {
                using System;

                public sealed class A : IDisposable
                {
                    public void Dispose() { }
                }

                public sealed class Disposer
                {
                    public int this[A a]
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
        using var scope = Assert.EnterMultipleScope();
        Assert.That(Analysis.Diagnostics(Caller, json: null, library: Code.Types + Library), Is.EqualTo(["IDISP001 10", "IDISP001 16"]));
        Assert.That(Analysis.Diagnostics(Caller, Code.Configuration("Library", Entry), library: Code.Types + Library), Is.Empty);
        Assert.That(Analysis.Diagnostics(Callee, json: null), Is.EqualTo(["IDISP007 16"]));
        Assert.That(Analysis.Diagnostics(Callee, Code.Configuration("Project", "0|N2.Disposer.this[N2.A]|Disposer|N2")), Is.Empty);
    }

    // The constructor of a type that is not disposable acquires ownership like a method: there is no instance to dispose later.
    [Test]
    public static void ConstructorOfNonDisposableType()
    {
        const string Entry = "0|N.Registry.Registry(N.A)|Registry|N";
        const string Library = """
            namespace N
            {
                using System;

                public sealed class A : IDisposable
                {
                    public void Dispose() { }
                }

                public class Registry
                {
                    public Registry(A a) => a.Dispose();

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
        using var scope = Assert.EnterMultipleScope();
        Assert.That(Analysis.Diagnostics(Caller, json: null, library: Library), Is.EqualTo(["IDISP004 8", "IDISP001 17", "IDISP004 24", "IDISP004 30"]));
        Assert.That(Analysis.Diagnostics(Caller, Code.Configuration("Library", Entry), library: Library), Is.Empty);
        Assert.That(Analysis.Diagnostics(Library + Caller, Code.Configuration("Project", Entry)), Is.Empty);
    }

    // The compiler displays an init accessor as N.P.Content.init, and the documented form of a setter also names it.
    [TestCase("0|N.P.Content.set|P|N")]
    [TestCase("0|N.P.Content.init|P|N")]
    public static void SetterEntryMatchesInitAccessor(string entry)
    {
        const string Source = """
            namespace N
            {
                using System;

                public sealed class A : IDisposable
                {
                    public void Dispose() { }
                }

                public sealed class P : IDisposable
                {
                    public A? Content { get; init; }

                    public void Dispose() => this.Content?.Dispose();
                }
            }
            """;
        using var scope = Assert.EnterMultipleScope();
        Assert.That(Analysis.Diagnostics(Source, json: null), Is.EqualTo(["IDISP007 14"]));
        Assert.That(Analysis.Diagnostics(Source, Code.Configuration("Project", entry)), Is.Empty);
    }

    // An auto-property whose setter acquires ownership is checked like a declared backing field.
    [TestCase("0|N.P.Content.set|P|N")]
    [TestCase("0|N.I.Content.set|I|N")]
    public static void AutoProperty(string entry)
    {
        const string Source = """
            namespace N
            {
                using System;

                public sealed class A : IDisposable
                {
                    public void Dispose() { }
                }

                public interface I
                {
                    A? Content { get; set; }
                }

                public sealed class P : I, IDisposable
                {
                    public A? Content { get; set; }

                    public void Dispose() { }
                }
            }
            """;
        using var scope = Assert.EnterMultipleScope();
        Assert.That(Analysis.Diagnostics(Source, json: null), Is.Empty);
        Assert.That(Analysis.Diagnostics(Source, Code.Configuration("Project", entry)), Is.EqualTo(["IDISP002 17"]));
    }

    // An entry on the primary constructor of a record applies to the property that the parameter initializes.
    [TestCase("")]
    [TestCase("public A A { get; init; } = A;")]
    public static void PositionalRecordParameter(string property)
    {
        var source = $$"""
            namespace N
            {
                using System;

                public sealed class A : IDisposable
                {
                    public void Dispose() { }
                }

                public sealed record R(A A) : IDisposable
                {
                    {{property}}

                    public void Dispose() => this.A.Dispose();
                }
            }
            """;
        using var scope = Assert.EnterMultipleScope();
        Assert.That(Analysis.Diagnostics(source, json: null), Is.EqualTo(["IDISP007 14"]));
        Assert.That(Analysis.Diagnostics(source, Code.Configuration("Project", "0|N.R.R(N.A)|R|N")), Is.Empty);
    }

    // An entry on a primary constructor applies to the parameter that a member captures and to the property of a positional record.
    [TestCase("class", "(A a)", "public A Get() => a;")]
    [TestCase("record", "(A A)", "")]
    public static void PrimaryConstructorParameter(string kind, string parameters, string member)
    {
        var source = $$"""
            namespace N
            {
                using System;

                public sealed class A : IDisposable
                {
                    public void Dispose() { }
                }

                public sealed {{kind}} P{{parameters}}
                {
                    {{member}}
                }
            }
            """;
        using var scope = Assert.EnterMultipleScope();
        Assert.That(Analysis.Diagnostics(source, json: null), Is.Empty);
        Assert.That(Analysis.Diagnostics(source, Code.Configuration("Project", "0|N.P.P(N.A)|P|N")), Is.EqualTo(["IDISP006 10"]));
    }

    // The value that the parameter receives is lost when the parameter is assigned again.
    [Test]
    public static void ParameterReassigned()
    {
        const string Source = """
            namespace N
            {
                using System;

                public sealed class A : IDisposable
                {
                    public void Dispose() { }
                }

                public static class U
                {
                    public static void M(A a)
                    {
                        a = new A();
                        a.Dispose();
                    }
                }
            }
            """;
        using var scope = Assert.EnterMultipleScope();
        Assert.That(Analysis.Diagnostics(Source, json: null), Is.Empty);
        Assert.That(Analysis.Diagnostics(Source, Code.Configuration("Project", "0|N.U.M(N.A)|U|N")), Is.EqualTo(["IDISP003 14"]));
    }

    // Like a local that was assigned a created value, the parameter is not used after it is disposed.
    [Test]
    public static void ParameterUsedAfterDispose()
    {
        const string Source = """
            namespace N
            {
                using System;

                public sealed class A : IDisposable
                {
                    public void Dispose() { }
                }

                public static class U
                {
                    public static void M(A a)
                    {
                        a.Dispose();
                        Console.WriteLine(a);
                    }
                }
            }
            """;
        using var scope = Assert.EnterMultipleScope();
        Assert.That(Analysis.Diagnostics(Source, json: null), Is.EqualTo(["IDISP007 14"]));
        Assert.That(Analysis.Diagnostics(Source, Code.Configuration("Project", "0|N.U.M(N.A)|U|N")), Is.EqualTo(["IDISP016 14"]));
    }
}
