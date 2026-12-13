namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    internal static class FactoryWithoutBody
    {
        private static readonly LocalDeclarationAnalyzer Analyzer = new();
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP001DisposeCreated);

        private const string Types = """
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

        private const string TupleTypes = """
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
        [TestCase("IFactory factory", "factory.Create()")]
        [TestCase("IFactory factory", "factory.CreateNamed(string.Empty)")]
        [TestCase("IFactory factory", "factory.OpenExisting()")]
        [TestCase("IFactory factory", "factory.CreateOf<Disposable>()")]
        [TestCase("IFactory factory", "await factory.CreateAsync()")]
        [TestCase("IFactory factory", "await factory.CreateAsync().ConfigureAwait(false)")]
        [TestCase("IFactory factory", "await factory.OpenAsync()")]
        [TestCase("IFactory factory", "await factory.OpenAsync().AsTask()")]
        [TestCase("IFactory factory", "await factory.OpenAsync().AsTask().ConfigureAwait(false)")]
        [TestCase("IFactory factory", "factory.OpenAsync().AsTask().Result")]
        [TestCase("IFactory factory", "factory.OpenAsync().AsTask().GetAwaiter().GetResult()")]
        [TestCase("FactoryBase factory", "factory.Create()")]
        [TestCase("IFactory<Disposable> factory", "factory.Create()")]
        [TestCase("IFactory factory", "factory.OpenExisting() ?? factory.Current")]
        public static void NamedAsCreating(string parameter, string expression)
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
                            ↓var value = EXPRESSION;
                            return value?.ToString();
                        }
                    }
                }
                """.AssertReplace("IFactory factory", parameter).AssertReplace("EXPRESSION", expression);
            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, Types, code);
        }

        // The task is held by a local, the value that it returns is created.
        [TestCase("var task = factory.CreateAsync();", "await task")]
        [TestCase("var task = factory.OpenAsync().AsTask();", "await task")]
        [TestCase("var task = factory.OpenAsync().AsTask();", "await task.ConfigureAwait(false)")]
        [TestCase("var task = factory.OpenAsync().AsTask();", "task.Result")]
        [TestCase("var task = factory.OpenAsync().AsTask();", "task.GetAwaiter().GetResult()")]
        public static void TaskInLocal(string statements, string expression)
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
                            STATEMENTS
                            ↓var value = EXPRESSION;
                            return value?.ToString();
                        }
                    }
                }
                """.AssertReplace("STATEMENTS", statements).AssertReplace("EXPRESSION", expression);
            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, Types, code);
        }

        [TestCase("this.Expression()")]
        [TestCase("this.Local()")]
        [TestCase("this.Block(true)")]
        [TestCase("this.Twice()")]
        [TestCase("this.Coalesce()")]
        [TestCase("this.Property")]
        [TestCase("LocalFunction()")]
        [TestCase("this.factory.Extension()")]
        [TestCase("await this.Async()")]
        [TestCase("await this.AsyncLocal()")]
        [TestCase("await this.Task()")]
        [TestCase("await this.Task().ConfigureAwait(false)")]
        [TestCase("this.template.Open()")]
        [TestCase("(await this.template.OpenAsync())")]
        public static void Wrapped(string expression)
        {
            var template = """
                namespace N
                {
                    using System.Threading.Tasks;

                    public abstract class Template
                    {
                        public Disposable Open() => this.OpenCore();

                        public async Task<Disposable> OpenAsync() => await this.OpenCoreAsync().ConfigureAwait(false);

                        protected abstract Disposable OpenCore();

                        protected abstract Task<Disposable> OpenCoreAsync();
                    }

                    public static class Extensions
                    {
                        public static Disposable Extension(this IFactory factory) => factory.Create();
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

                        private Disposable Property => this.factory.Create();

                        public async Task<string?> M()
                        {
                            await System.Threading.Tasks.Task.Yield();
                            ↓var value = EXPRESSION;
                            return value?.ToString();

                            Disposable LocalFunction() => this.factory.Create();
                        }

                        private Disposable Expression() => this.factory.Create();

                        private Disposable Local()
                        {
                            var local = this.factory.Create();
                            return local;
                        }

                        private Disposable Block(bool b)
                        {
                            if (b)
                            {
                                return this.factory.CreateNamed(string.Empty);
                            }

                            return this.factory.Get();
                        }

                        private Disposable Twice() => this.Expression();

                        private Disposable Coalesce() => this.factory.OpenExisting() ?? this.factory.Current;

                        private async Task<Disposable> Async() => await this.factory.CreateAsync();

                        private async Task<Disposable> AsyncLocal()
                        {
                            var local = await this.factory.CreateAsync().ConfigureAwait(false);
                            return local;
                        }

                        private Task<Disposable> Task() => this.factory.CreateAsync();
                    }
                }
                """.AssertReplace("EXPRESSION", expression);
            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, Types, template, code);
        }

        // The override is abstract too, so it has no body either.
        [Test]
        public static void WrappedAbstractMethodWithAbstractOverride()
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
                    public abstract class C : Template
                    {
                        public string? M()
                        {
                            ↓var value = this.Open();
                            return value.ToString();
                        }

                        protected abstract override Disposable OpenCore();
                    }
                }
                """;
            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, Types, template, code);
        }

        [TestCase("↓var pair = factory.CreatePair();")]
        [TestCase("↓var pair = factory.CreateReferencePair();")]
        [TestCase("↓var pair = factory.OpenNumbered();")]
        [TestCase("↓var pair = await factory.CreatePairAsync();")]
        [TestCase("↓var pair = await factory.OpenPairAsync().ConfigureAwait(false);")]
        [TestCase("↓var pair = Wrapped(factory);")]
        public static void Tuple(string statement)
        {
            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, Types, TupleTypes, TupleCode(statement, "pair.Item2"));
        }

        [TestCase("var (↓a, ↓b) = factory.CreatePair();")]
        [TestCase("var (number, ↓b) = factory.OpenNumbered();")]
        [TestCase("var (↓a, ↓b) = await factory.CreatePairAsync();")]
        [TestCase("var (↓a, ↓b) = await factory.OpenPairAsync().ConfigureAwait(false);")]
        [TestCase("var (↓a, ↓b) = Wrapped(factory);")]
        public static void DeconstructedTuple(string statement)
        {
            RoslynAssert.Diagnostics(new AssignmentAnalyzer(), ExpectedDiagnostic, Types, TupleTypes, TupleCode(statement, "b"));
        }

        [Test]
        public static void DeconstructedReferenceTuple()
        {
            var code = TupleCode("var (↓a, ↓b) = factory.CreateReferencePair();", "b").AssertReplace("using System.Threading.Tasks;", "using System;\n    using System.Threading.Tasks;");
            RoslynAssert.Diagnostics(new AssignmentAnalyzer(), ExpectedDiagnostic, Types, TupleTypes, code);
        }

        // The marshaller creates a new handle for each call of a method without a body.
        [TestCase("NativeMethods.CreateFileW(\"a\")")]
        [TestCase("NativeMethods.OpenProcess(1)")]
        [TestCase("NativeMethods.OpenPartial(1)")]
        [TestCase("NativeMethods.Wrapped()")]
        [TestCase("CreateLocal(1)")]
        public static void Extern(string expression)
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
                #pragma warning disable CS8321 // CreateLocal is used by one of the test cases.
                namespace N
                {
                    using System.Runtime.InteropServices;
                    using Microsoft.Win32.SafeHandles;

                    public static class C
                    {
                        public static bool M()
                        {
                            ↓var handle = EXPRESSION;
                            return handle.IsInvalid;

                            [DllImport("kernel32.dll")]
                            static extern SafeFileHandle CreateLocal(int id);
                        }
                    }
                }
                """.AssertReplace("EXPRESSION", expression);
            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, nativeMethods, code);
        }

        private static string TupleCode(string statement, string use)
        {
            return """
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

                        public static (Disposable A, Disposable B) Wrapped(ITupleFactory factory) => factory.CreatePair();
                    }
                }
                """.AssertReplace("STATEMENT", statement).AssertReplace("USE", use);
        }
    }
}
