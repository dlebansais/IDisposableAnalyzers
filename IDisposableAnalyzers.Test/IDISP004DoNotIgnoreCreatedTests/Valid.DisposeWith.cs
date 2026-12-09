namespace IDisposableAnalyzers.Test.IDISP004DoNotIgnoreCreatedTests;

using System.Linq;
using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid
{
    private const string ExtensionBlockDisposeWith = @"
namespace N
{
    using System;
    using System.Reactive.Disposables;

    public static class DisposableExtensions
    {
        extension<T>(T item)
            where T : IDisposable
        {
            public T DisposeWith(CompositeDisposable compositeDisposable)
            {
                compositeDisposable.Add(item);
                return item;
            }
        }
    }
}";

    private const string ExtensionMethodDisposeWith = @"
namespace N
{
    using System;
    using System.Reactive.Disposables;

    public static class DisposableExtensions
    {
        public static T DisposeWith<T>(this T item, CompositeDisposable compositeDisposable)
            where T : IDisposable
        {
            compositeDisposable.Add(item);
            return item;
        }
    }
}";

    private const string CreatedDisposedWith = @"
namespace N
{
    using System;
    using System.IO;

    public sealed class C : IDisposable
    {
        private readonly System.Reactive.Disposables.CompositeDisposable disposable = new();

        public C(IObservable<Stream> observable)
        {
            File.OpenRead(string.Empty).DisposeWith(this.disposable);
        }

        public void Dispose()
        {
            this.disposable.Dispose();
        }
    }
}";

    [TestCase("File.OpenRead(string.Empty).DisposeWith(this.disposable);")]
    [TestCase("observable.Subscribe(x => Console.WriteLine(x)).DisposeWith(this.disposable);")]
    [TestCase("DisposableExtensions.DisposeWith(File.OpenRead(string.Empty), this.disposable);")]
    public static void DisposeWithExtensionBlockMember(string statement)
    {
        var code = CreatedDisposedWith.AssertReplace("File.OpenRead(string.Empty).DisposeWith(this.disposable);", statement);
        RoslynAssert.Valid(Analyzer, [ExtensionBlockDisposeWith, code], settings: LibrarySettings.Reactive);
    }

    [TestCase("File.OpenRead(string.Empty).DisposeWith(this.disposable);")]
    [TestCase("observable.Subscribe(x => Console.WriteLine(x)).DisposeWith(this.disposable);")]
    [TestCase("DisposableExtensions.DisposeWith(File.OpenRead(string.Empty), this.disposable);")]
    public static void DisposeWithExtensionMethod(string statement)
    {
        var code = CreatedDisposedWith.AssertReplace("File.OpenRead(string.Empty).DisposeWith(this.disposable);", statement);
        RoslynAssert.Valid(Analyzer, [ExtensionMethodDisposeWith, code], settings: LibrarySettings.Reactive);
    }

    // ReactiveUI 28 declares DisposeWith in an extension block of a compiled assembly.
    [TestCase("File.OpenRead(string.Empty).DisposeWith(this.disposable);")]
    [TestCase("observable.Subscribe(x => Console.WriteLine(x)).DisposeWith(this.disposable);")]
    [TestCase("DisposableExtensions.DisposeWith(File.OpenRead(string.Empty), this.disposable);")]
    public static void DisposeWithCompiledExtensionBlockMember(string statement)
    {
        var binary = BinaryReference.Compile(@"
namespace N
{
    using System;
    using System.Collections.Generic;

    public static class DisposableExtensions
    {
        extension<T>(T item)
            where T : IDisposable
        {
            public T DisposeWith(ICollection<IDisposable> compositeDisposable)
            {
                compositeDisposable.Add(item);
                return item;
            }
        }
    }
}");
        var code = CreatedDisposedWith.AssertReplace("File.OpenRead(string.Empty).DisposeWith(this.disposable);", statement);
        RoslynAssert.Valid(Analyzer, code, settings: LibrarySettings.Reactive.WithMetadataReferences(x => x.Append(binary)));
    }

    // ReactiveUI 28 declares DisposeWith in an extension block of ReactiveUI.Primitives.LinqExtensions.
    [TestCase("File.OpenRead(string.Empty).DisposeWith(this.disposable);")]
    [TestCase("observable.Subscribe(observer).DisposeWith(this.disposable);")]
    [TestCase("ReactiveUI.ReactiveCommand.Create(() => Console.WriteLine(\"Hi\")).DisposeWith(this.disposable);")]
    [TestCase("LinqExtensions.DisposeWith(File.OpenRead(string.Empty), this.disposable);")]
    public static void DisposeWithReactiveUi(string statement)
    {
        var code = CreatedDisposedWith.AssertReplace("using System.IO;", "using System.IO;\r\n    using ReactiveUI.Primitives;")
                                      .AssertReplace("System.Reactive.Disposables.CompositeDisposable", "ReactiveUI.Primitives.Disposables.MultipleDisposable")
                                      .AssertReplace("public C(IObservable<Stream> observable)", "public C(IObservable<Stream> observable, IObserver<Stream> observer)")
                                      .AssertReplace("File.OpenRead(string.Empty).DisposeWith(this.disposable);", statement);
        RoslynAssert.Valid(Analyzer, code);
    }

    [TestCase("System.Reactive.Disposables.Fluent", "File.OpenRead(string.Empty).DisposeWith(this.disposable);")]
    [TestCase("System.Reactive.Disposables.Fluent", "observable.Subscribe(x => Console.WriteLine(x)).DisposeWith(this.disposable);")]
    [TestCase("System.Reactive.Disposables.Fluent", "DisposableExtensions.DisposeWith(File.OpenRead(string.Empty), this.disposable);")]
    [TestCase("System.Reactive.Disposables", "File.OpenRead(string.Empty).DisposeWith(this.disposable);")]
    [TestCase("System.Reactive.Disposables", "observable.Subscribe(x => Console.WriteLine(x)).DisposeWith(this.disposable);")]
    [TestCase("System.Reactive.Disposables", "DisposableMixins.DisposeWith(File.OpenRead(string.Empty), this.disposable);")]
    public static void DisposeWithReactive(string namespaceName, string statement)
    {
        var code = CreatedDisposedWith.AssertReplace("using System.IO;", $"using System.IO;\r\n    using {namespaceName};")
                                      .AssertReplace("File.OpenRead(string.Empty).DisposeWith(this.disposable);", statement);
        RoslynAssert.Valid(Analyzer, code, settings: LibrarySettings.Reactive);
    }
}
