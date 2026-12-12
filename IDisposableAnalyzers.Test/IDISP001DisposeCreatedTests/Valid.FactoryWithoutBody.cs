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
}
