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

        // https://github.com/DotNetAnalyzers/IDisposableAnalyzers/issues/521
        [TestCase("IFactory factory", "factory.Create()")]
        [TestCase("IFactory factory", "factory.CreateNamed(string.Empty)")]
        [TestCase("IFactory factory", "factory.OpenExisting()")]
        [TestCase("IFactory factory", "factory.CreateOf<Disposable>()")]
        [TestCase("IFactory factory", "await factory.CreateAsync()")]
        [TestCase("IFactory factory", "await factory.CreateAsync().ConfigureAwait(false)")]
        [TestCase("IFactory factory", "await factory.OpenAsync()")]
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
    }
}
