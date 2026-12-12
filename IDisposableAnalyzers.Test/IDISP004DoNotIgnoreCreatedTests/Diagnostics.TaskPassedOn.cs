namespace IDisposableAnalyzers.Test.IDISP004DoNotIgnoreCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    private const string TaskFactoryTypes = """
        namespace N
        {
            using System;
            using System.Threading.Tasks;

            public sealed class Disposable : IDisposable
            {
                public int Value => 1;

                public void Dispose()
                {
                }
            }

            public interface IFactory
            {
                Task<Disposable> CreateAsync();

                ValueTask<Disposable> OpenAsync();
            }
        }
        """;

    [TestCase("await ↓factory.OpenAsync().AsTask();")]
    [TestCase("_ = ↓factory.OpenAsync().AsTask();")]
    [TestCase("return (await ↓factory.OpenAsync().AsTask()).Value;")]
    [TestCase("await Task.WhenAll(↓factory.CreateAsync());")]
    [TestCase("await Task.WhenAll(↓factory.CreateAsync()).ConfigureAwait(false);")]
    [TestCase("await Task.WhenAll(new[] { ↓factory.CreateAsync() });")]
    [TestCase("_ = await Task.WhenAll(↓factory.CreateAsync());")]
    [TestCase("_ = Task.WhenAll(↓factory.CreateAsync());")]
    [TestCase("Task.WhenAll(↓factory.CreateAsync()).Wait();")]
    [TestCase("var ds = await Task.WhenAll(↓factory.CreateAsync());")]
    [TestCase("var ds = await Task.WhenAll(↓factory.CreateAsync()); return ds.Length;")]
    [TestCase("var task = Task.WhenAll(↓factory.CreateAsync()); await task;")]
    [TestCase("var task = Task.WhenAll(↓factory.CreateAsync()); task.Wait();")]
    [TestCase("var task = Task.WhenAll(↓factory.CreateAsync()); var ds = await task; return ds.Length;")]
    [TestCase("return (await Task.WhenAll(↓factory.CreateAsync())).Length;")]
    [TestCase("return Use(await Task.WhenAll(↓factory.CreateAsync()));")]
    [TestCase("Console.WriteLine(await Task.WhenAll(↓factory.CreateAsync()));")]
    [TestCase("await Task.WhenAll(↓factory.CreateAsync(), Task.Delay(1));")]
    [TestCase("await Task.WhenAll(↓factory.CreateAsync()).ContinueWith(t => t.Result.Length);")]
    [TestCase("var first = await Task.WhenAny(↓factory.CreateAsync(), Task.FromResult(new Disposable())); using var d = await first;")]
    [TestCase("return await ↓factory.CreateAsync().ContinueWith(t => t.Result.Value);")]
    [TestCase("return await ↓factory.CreateAsync().ContinueWith(t => { var d = t.Result; return d.Value; });")]
    [TestCase("await ↓factory.CreateAsync().ContinueWith(t => Console.WriteLine(t.Result));")]
    [TestCase("await ↓factory.CreateAsync().ContinueWith(_ => Console.WriteLine());")]
    [TestCase("await ↓factory.CreateAsync().ContinueWith(t => t.Result);")]
    [TestCase("await ↓factory.CreateAsync().ContinueWith(t => { return t.Result; });")]
    [TestCase("await ↓factory.CreateAsync().ContinueWith(t => { }, CancellationToken.None);")]
    [TestCase("await ↓factory.OpenAsync().AsTask().ContinueWith(t => t.Result.Value);")]
    public static void TaskPassedOn(string statements)
    {
        var code = """
            #pragma warning disable CS0162 // Some test cases return before the last statement.
            namespace N
            {
                using System;
                using System.Collections.Generic;
                using System.IO;
                using System.Linq;
                using System.Net.Http;
                using System.Threading;
                using System.Threading.Tasks;

                public class C
                {
                    public static readonly Type[] Types = [typeof(List<int>), typeof(Stream), typeof(Enumerable), typeof(CancellationToken)];

                    private Disposable[]? items;

                    public int Count => this.items?.Length ?? 0;

                    public void Clear() => this.items = null;

                    public async Task<int> M(IFactory factory, HttpClient client)
                    {
                        await Task.Yield();
                        STATEMENTS
                        return 0;
                    }

                    private static void DisposeAll(IEnumerable<Disposable> disposables)
                    {
                        foreach (var disposable in disposables)
                        {
                            disposable.Dispose();
                        }
                    }

                    private static int Use(Disposable[] disposables) => disposables.Length;
                }
            }
            """.AssertReplace("STATEMENTS", statements);
        RoslynAssert.Diagnostics(new CreationAnalyzer(), ExpectedDiagnostic.Create(Descriptors.IDISP004DoNotIgnoreCreated), TaskFactoryTypes, code);
    }
}
