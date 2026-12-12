namespace IDisposableAnalyzers.Test.Helpers;

using System.Linq;
using System.Threading;
using Gu.Roslyn.Asserts;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using NUnit.Framework;

internal static partial class DisposableTests
{
    internal static class IsCreationCached
    {
        private static readonly MetadataReference Library = BinaryReference.Compile("""
            #nullable enable
            namespace Library
            {
                using System;
                using System.Threading.Tasks;

                public sealed class Disposable : IDisposable
                {
                    public void Dispose()
                    {
                    }
                }

                public class Cache
                {
                    public Disposable GetOrCreateDisposable(Func<Disposable> create) => create();

                    public Disposable GetOrder() => new Disposable();

                    public Disposable GetOr() => new Disposable();

                    public Disposable CreateOrGet() => new Disposable();

                    public T GetOrSet<T>(Func<T> create) => create();

                    public T? GetOrCreate<T>(Func<T> create) => create();

                    public Task<T?> GetOrCreateAsync<T>(Func<T> create) => Task.FromResult<T?>(create());

                    public ValueTask<Disposable> GetOrAddAsync(Func<Disposable> create) => new(create());

                    public (Disposable, int) GetOrAddPair(Func<Disposable> create) => (create(), 1);

                    public T? Get<T>(string key) => default;

                    public T? Create<T>() => default;
                }
            }
            """);

        // https://github.com/DotNetAnalyzers/IDisposableAnalyzers/issues/552
        [TestCase("cache.GetOrCreateDisposable(() => new Disposable())",        false)]
        [TestCase("cache.GetOrder()",                                           true)]
        [TestCase("cache.GetOr()",                                              true)]
        [TestCase("cache.CreateOrGet()",                                        true)]
        [TestCase("cache.GetOrSet(() => new Disposable())",                     false)]
        [TestCase("cache.GetOrCreate(() => new Disposable())",                  false)]
        [TestCase("await cache.GetOrCreateAsync(() => new Disposable())",       false)]
        [TestCase("cache.GetOrCreateAsync(() => new Disposable()).Result",      false)]
        [TestCase("await cache.GetOrAddAsync(() => new Disposable())",          false)]
        [TestCase("cache.Get<Disposable>(string.Empty)",                        false)]
        [TestCase("cache.Get<Disposable>(string.Empty)!",                       false)]
        [TestCase("cache.Create<Disposable>()",                                 true)]
        public static void MethodWithoutSource(string expression, bool expected)
        {
            var code = """
                #nullable enable
                namespace N
                {
                    using System.Threading.Tasks;
                    using Library;

                    class C
                    {
                        static async Task M(Cache cache)
                        {
                            await Task.Yield();
                            var value = EXPRESSION;
                        }
                    }
                }
                """.AssertReplace("EXPRESSION", expression);
            var syntaxTree = CSharpSyntaxTree.ParseText(code);
            var compilation = CSharpCompilation.Create("test", new[] { syntaxTree }, Settings.Default.MetadataReferences.Append(Library), new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
            var semanticModel = compilation.GetSemanticModel(syntaxTree);
            var value = syntaxTree.FindEqualsValueClause("= " + expression).Value;
            using var scope = Assert.EnterMultipleScope();
            Assert.That(compilation.GetDiagnostics().Where(x => x.Severity == DiagnosticSeverity.Error), Is.Empty);
            Assert.That(Disposable.IsCreation(value, semanticModel, CancellationToken.None), Is.EqualTo(expected));
        }

        [Test]
        public static void ElementOfTupleWithoutSource()
        {
            var code = """
                namespace N
                {
                    using Library;

                    public static class C
                    {
                        public static int M(Cache cache)
                        {
                            var (value, number) = cache.GetOrAddPair(() => new Disposable());
                            return value.GetHashCode() + number;
                        }
                    }
                }
                """;
            var settings = Settings.Default.WithMetadataReferences(x => x.Append(Library));
            RoslynAssert.Valid(new AssignmentAnalyzer(), code, settings: settings);
        }
    }
}
