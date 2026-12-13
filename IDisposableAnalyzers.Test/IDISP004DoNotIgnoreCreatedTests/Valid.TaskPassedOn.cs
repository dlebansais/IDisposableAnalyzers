namespace IDisposableAnalyzers.Test.IDISP004DoNotIgnoreCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid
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

    [TestCase("using var d = await factory.OpenAsync().AsTask();")]
    [TestCase("using var d = await factory.OpenAsync().AsTask().ConfigureAwait(false);")]
    [TestCase("using var d = factory.OpenAsync().AsTask().Result;")]
    [TestCase("using var d = factory.OpenAsync().AsTask().GetAwaiter().GetResult();")]
    [TestCase("using (await factory.OpenAsync().AsTask()) { }")]
    [TestCase("var task = factory.OpenAsync().AsTask(); using var d = await task;")]
    [TestCase("var task = factory.OpenAsync().AsTask(); using var d = task.Result;")]
    [TestCase("var task = factory.OpenAsync().AsTask(); await task.ContinueWith(t => t.Result.Dispose());")]
    public static void AsTask(string statements)
    {
        ValidTask(statements);
    }

    [TestCase("var ds = await Task.WhenAll(factory.CreateAsync(), factory.CreateAsync()); foreach (var d in ds) d.Dispose();")]
    [TestCase("var ds = await Task.WhenAll(factory.CreateAsync(), factory.CreateAsync()).ConfigureAwait(false); foreach (var d in ds) d.Dispose();")]
    [TestCase("var ds = await Task.WhenAll(client.GetStreamAsync(string.Empty), client.GetStreamAsync(string.Empty)); foreach (var d in ds) d.Dispose();")]
    [TestCase("var ds = await Task.WhenAll(factory.OpenAsync().AsTask(), factory.OpenAsync().AsTask()); foreach (var d in ds) d.Dispose();")]
    [TestCase("var ds = await Task.WhenAll(new[] { factory.CreateAsync(), factory.CreateAsync() }); foreach (var d in ds) d.Dispose();")]
    [TestCase("var ds = await Task.WhenAll([factory.CreateAsync(), factory.CreateAsync()]); foreach (var d in ds) d.Dispose();")]
    [TestCase("var ds = await Task.WhenAll(factory.CreateAsync(), factory.CreateAsync()); Console.WriteLine(ds.Length); ds[0].Dispose(); ds[1].Dispose();")]
    [TestCase("var ds = await Task.WhenAll(factory.CreateAsync()); using var d = ds[0];")]
    [TestCase("var ds = await Task.WhenAll(factory.CreateAsync()); DisposeAll(ds);")]
    [TestCase("var ds = await Task.WhenAll(factory.CreateAsync()); ds.ToList().ForEach(d => d.Dispose());")]
    [TestCase("var ds = await Task.WhenAll(factory.CreateAsync()); this.items = ds;")]
    [TestCase("var ds = Task.WhenAll(factory.CreateAsync()).Result; foreach (var d in ds) d.Dispose();")]
    [TestCase("var ds = Task.WhenAll(factory.CreateAsync()).GetAwaiter().GetResult(); foreach (var d in ds) d.Dispose();")]
    [TestCase("var task = Task.WhenAll(factory.CreateAsync(), factory.CreateAsync()); var ds = await task; foreach (var d in ds) d.Dispose();")]
    [TestCase("var task = Task.WhenAll(factory.CreateAsync(), factory.CreateAsync()); task.Wait(); foreach (var d in task.Result) d.Dispose();")]
    [TestCase("foreach (var d in await Task.WhenAll(factory.CreateAsync())) d.Dispose();")]
    [TestCase("this.items = await Task.WhenAll(factory.CreateAsync());")]
    [TestCase("Disposable[] ds; ds = await Task.WhenAll(factory.CreateAsync()); foreach (var d in ds) d.Dispose();")]
    [TestCase("DisposeAll(await Task.WhenAll(factory.CreateAsync()));")]
    [TestCase("(await Task.WhenAll(factory.CreateAsync())).ToList().ForEach(d => d.Dispose());")]
    [TestCase("using var d = (await Task.WhenAll(factory.CreateAsync()))[0];")]
    [TestCase("await Task.WhenAll(factory.CreateAsync()).ContinueWith(t => { foreach (var d in t.Result) d.Dispose(); });")]
    public static void WhenAll(string statements)
    {
        ValidTask(statements);
    }

    [TestCase("return await factory.CreateAsync().ContinueWith(t => { using var d = t.Result; return d.Value; });")]
    [TestCase("return await factory.CreateAsync().ContinueWith(async t => { using var d = await t; return d.Value; }).Unwrap();")]
    [TestCase("return await factory.CreateAsync().ContinueWith((t, _) => { using (t.Result) { return 1; } }, null);")]
    [TestCase("await factory.CreateAsync().ContinueWith(t => t.Result.Dispose());")]
    [TestCase("await factory.CreateAsync().ContinueWith(t => { t.Result.Dispose(); });")]
    [TestCase("await factory.CreateAsync().ContinueWith(delegate(Task<Disposable> t) { t.Result.Dispose(); });")]
    [TestCase("await factory.CreateAsync().ContinueWith(t => { var d = t.Result; d.Dispose(); });")]
    [TestCase("await factory.OpenAsync().AsTask().ContinueWith(t => t.Result.Dispose());")]
    [TestCase("using var d = await factory.CreateAsync().ContinueWith(t => t.Result);")]
    [TestCase("using var d = await factory.CreateAsync().ContinueWith(t => { return t.Result; });")]
    public static void ContinueWith(string statements)
    {
        ValidTask(statements);
    }

    [TestCase("Task<Disposable[]> M(IFactory factory) => Task.WhenAll(factory.CreateAsync(), factory.CreateAsync());")]
    [TestCase("async Task<Disposable[]> M(IFactory factory) => await Task.WhenAll(factory.CreateAsync(), factory.CreateAsync());")]
    [TestCase("async Task<Disposable[]> M(IFactory factory) { var ds = await Task.WhenAll(factory.CreateAsync()); return ds; }")]
    [TestCase("Task<Disposable> M(IFactory factory) => factory.OpenAsync().AsTask();")]
    [TestCase("Task<int> M(IFactory factory) => factory.CreateAsync().ContinueWith(t => { using var d = t.Result; return d.Value; });")]
    [TestCase("Task<Disposable> M(IFactory factory) => factory.CreateAsync().ContinueWith(t => t.Result);")]
    public static void ReturnedTask(string method)
    {
        var code = """
            namespace N
            {
                using System.Threading.Tasks;

                public static class C
                {
                    public static METHOD
                }
            }
            """.AssertReplace("METHOD", method);
        RoslynAssert.Valid(Analyzer, TaskFactoryTypes, code);
    }

    private static void ValidTask(string statements)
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
        RoslynAssert.Valid(Analyzer, TaskFactoryTypes, code);
    }
}
