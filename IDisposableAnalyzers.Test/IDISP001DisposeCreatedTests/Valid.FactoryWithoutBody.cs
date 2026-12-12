namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid<T>
{
    private const string FactoryTypes = """
        namespace N
        {
            using System;
            using System.Threading.Tasks;

            public sealed class Disposable : IDisposable
            {
                public void Dispose()
                {
                }
            }

            public interface IFactory
            {
                Disposable Current { get; }

                Disposable Create();

                Disposable CreateNamed(string name);

                Disposable? OpenExisting();

                T CreateOf<T>()
                    where T : IDisposable;

                Task<Disposable> CreateAsync();

                ValueTask<Disposable> OpenAsync();

                Disposable Get();

                Disposable GetOrCreate();

                Disposable CreatedLast();

                Disposable OpenedLast();

                Task<Disposable> GetAsync();

                object CreateObject();
            }

            public abstract class FactoryBase
            {
                public abstract Disposable Create();

                public abstract Disposable Get();

                public virtual Disposable CreateShared() => Shared;

                private static readonly Disposable Shared = new();
            }

            public interface IFactory<T>
            {
                T Create();
            }
        }
        """;

    private const string TupleFactoryTypes = """
        namespace N
        {
            using System.Threading.Tasks;

            public interface ITupleFactory
            {
                (Disposable A, Disposable B) CreatePair();

                System.Tuple<Disposable, Disposable> CreateReferencePair();

                (int Number, Disposable B) OpenNumbered();

                (object A, object B) CreateObjects();

                (Disposable A, Disposable B) GetPair();

                Task<(Disposable A, Disposable B)> CreatePairAsync();

                ValueTask<(Disposable A, Disposable B)> OpenPairAsync();

                Task<(Disposable A, Disposable B)> GetPairAsync();
            }
        }
        """;

    // https://github.com/DotNetAnalyzers/IDisposableAnalyzers/issues/521
    [TestCase("IFactory factory", "factory.Current")]
    [TestCase("IFactory factory", "factory.Get()")]
    [TestCase("IFactory factory", "factory.GetOrCreate()")]
    [TestCase("IFactory factory", "factory.CreatedLast()")]
    [TestCase("IFactory factory", "factory.OpenedLast()")]
    [TestCase("IFactory factory", "await factory.GetAsync()")]
    [TestCase("IFactory factory", "factory.CreateObject()")]
    [TestCase("FactoryBase factory", "factory.Get()")]
    [TestCase("FactoryBase factory", "factory.CreateShared()")]
    [TestCase("IFactory<object> factory", "factory.Create()")]
    public static void FactoryWithoutBodyNotNamedAsCreating(string parameter, string expression)
    {
        var code = """
            namespace N
            {
                using System.Threading.Tasks;

                public class C
                {
                    public async Task<string?> M(IFactory factory)
                    {
                        await Task.Yield();
                        var value = EXPRESSION;
                        return value?.ToString();
                    }
                }
            }
            """.AssertReplace("IFactory factory", parameter).AssertReplace("EXPRESSION", expression);
        RoslynAssert.Valid(Analyzer, FactoryTypes, code);
    }

    [TestCase("this.Expression()")]
    [TestCase("this.Local()")]
    [TestCase("LocalFunction()")]
    [TestCase("this.factory.Extension()")]
    [TestCase("await this.Async()")]
    [TestCase("await this.Task()")]
    [TestCase("this.template.Get()")]
    public static void WrappedFactoryWithoutBodyNotNamedAsCreating(string expression)
    {
        var template = """
            namespace N
            {
                public abstract class Template
                {
                    public Disposable Get() => this.GetCore();

                    protected abstract Disposable GetCore();
                }

                public static class Extensions
                {
                    public static Disposable Extension(this IFactory factory) => factory.Get();
                }
            }
            """;

        var code = """
            #pragma warning disable CS8321 // LocalFunction is used by one of the test cases.
            namespace N
            {
                using System.Threading.Tasks;

                public class C
                {
                    private readonly IFactory factory;
                    private readonly Template template;

                    public C(IFactory factory, Template template)
                    {
                        this.factory = factory;
                        this.template = template;
                    }

                    public async Task<string?> M()
                    {
                        await System.Threading.Tasks.Task.Yield();
                        var value = EXPRESSION;
                        return value?.ToString();

                        Disposable LocalFunction() => this.factory.Get();
                    }

                    private Disposable Expression() => this.factory.Get();

                    private Disposable Local()
                    {
                        var local = this.factory.Get();
                        return local;
                    }

                    private async Task<Disposable> Async() => await this.factory.GetAsync();

                    private Task<Disposable> Task() => this.factory.GetAsync();
                }
            }
            """.AssertReplace("EXPRESSION", expression);
        RoslynAssert.Valid(Analyzer, FactoryTypes, template, code);
    }

    // The override has a body, so the name of the abstract method does not matter, however many times the method that calls it is followed.
    [Test]
    public static void WrappedAbstractMethodOverriddenToReturnShared()
    {
        var template = """
            namespace N
            {
                public abstract class Template
                {
                    public Disposable Open() => this.OpenCore();

                    protected abstract Disposable OpenCore();
                }
            }
            """;

        var code = """
            namespace N
            {
                public class C : Template
                {
                    private static readonly Disposable Shared = new();

                    public string? M(bool b)
                    {
                        var value = this.Either(b);
                        return value.ToString();
                    }

                    protected override Disposable OpenCore() => Shared;

                    private Disposable Either(bool b) => b ? this.First() : this.Second();

                    private Disposable First() => this.Open();

                    private Disposable Second() => this.Open();
                }
            }
            """;
        RoslynAssert.Valid(Analyzer, FactoryTypes, template, code);
    }

    [TestCase("var pair = factory.GetPair();", "pair.Item2")]
    [TestCase("var pair = factory.CreateObjects();", "pair.Item2")]
    [TestCase("var pair = await factory.GetPairAsync();", "pair.Item2")]
    [TestCase("var pair = Wrapped(factory);", "pair.Item2")]
    [TestCase("var (a, b) = factory.GetPair();", "b")]
    [TestCase("var (a, b) = factory.CreateObjects();", "b")]
    [TestCase("var (a, b) = await factory.GetPairAsync();", "b")]
    [TestCase("var (a, b) = Wrapped(factory);", "b")]
    [TestCase("var (number, b) = factory.OpenNumbered(); b.Dispose();", "number")]
    public static void TupleFromFactoryWithoutBody(string statement, string use)
    {
        var code = """
            namespace N
            {
                using System.Threading.Tasks;

                public static class C
                {
                    public static async Task<string?> M(ITupleFactory factory)
                    {
                        await Task.Yield();
                        STATEMENT
                        return USE.ToString();
                    }

                    private static (Disposable A, Disposable B) Wrapped(ITupleFactory factory) => factory.GetPair();
                }
            }
            """.AssertReplace("STATEMENT", statement).AssertReplace("USE", use);
        RoslynAssert.Valid(Analyzer, FactoryTypes, TupleFactoryTypes, code);
    }

    [TestCase("NativeMethods.GetStdHandle(1)")]
    [TestCase("NativeMethods.OpenedHandle(1)")]
    [TestCase("NativeMethods.WrappedGet()")]
    public static void ExternNotNamedAsCreating(string expression)
    {
        var nativeMethods = """
            namespace N
            {
                using System.Runtime.InteropServices;
                using Microsoft.Win32.SafeHandles;

                public static partial class NativeMethods
                {
                    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
                    public static extern SafeFileHandle CreateFileW(string name);

                    [DllImport("kernel32.dll")]
                    public static extern SafeProcessHandle OpenProcess(int id);

                    [DllImport("kernel32.dll")]
                    public static extern SafeFileHandle GetStdHandle(int id);

                    [DllImport("kernel32.dll")]
                    public static extern SafeFileHandle OpenedHandle(int id);

                    public static partial SafeFileHandle OpenPartial(int id);

                    [DllImport("kernel32.dll")]
                    public static extern partial SafeFileHandle OpenPartial(int id);

                    public static SafeFileHandle Wrapped() => CreateFileW("a");

                    public static SafeFileHandle WrappedGet() => GetStdHandle(1);
                }
            }
            """;

        var code = """
            namespace N
            {
                public static class C
                {
                    public static bool M()
                    {
                        var handle = EXPRESSION;
                        return handle.IsInvalid;
                    }
                }
            }
            """.AssertReplace("EXPRESSION", expression);
        RoslynAssert.Valid(Analyzer, nativeMethods, code);
    }
}
