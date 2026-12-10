namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using Microsoft.CodeAnalysis;

// Methods returning tuples, compiled without source the analyzers could read, so that their signature decides which elements they create.
internal static class TupleFactory
{
    internal static readonly MetadataReference Reference = BinaryReference.Compile("""
        namespace BinaryReference
        {
            using System;
            using System.Threading.Tasks;

            public class Disposable : IDisposable
            {
                public void Dispose()
                {
                }
            }

            public class Factory : IDisposable
            {
                private static readonly Disposable Cached = new Disposable();

                public static (Disposable, Disposable) Create() => (new Disposable(), new Disposable());

                public static (Disposable, int) Open() => (new Disposable(), 1);

                public static (Disposable, Disposable) Get() => (new Disposable(), new Disposable());

                public static (Disposable, Disposable) Find() => (Cached, Cached);

                public static (Factory, Factory) Self() => (new Factory(), new Factory());

                public static (T, T) Generic<T>(T first, T second) => (first, second);

                public static (Disposable, Factory) Mixed() => (new Disposable(), new Factory());

                public static Task<(Disposable, Disposable)> CreateAsync() => Task.FromResult((new Disposable(), new Disposable()));

                public static ValueTask<(Disposable, Disposable)> GetValueAsync() => new ValueTask<(Disposable, Disposable)>((new Disposable(), new Disposable()));

                public void Dispose()
                {
                }
            }

            public interface IFactory<T>
            {
                T Create();

                T Open();

                T Get();
            }

            public static class DisposableExtensions
            {
                public static (Disposable, Disposable) Twice(this Disposable disposable) => (disposable, disposable);
            }
        }
        """);
}
