namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

// ReSharper disable once UnusedTypeParameter
internal static partial class Valid<T>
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

    private const string LocalDisposedWith = @"
namespace N
{
    using System;
    using System.IO;

    public sealed class C : IDisposable
    {
        private readonly System.Reactive.Disposables.CompositeDisposable disposable = new();

        public C()
        {
            var stream = File.OpenRead(string.Empty);
            stream.DisposeWith(this.disposable);
        }

        public void Dispose()
        {
            this.disposable.Dispose();
        }
    }
}";

    [TestCase("stream.DisposeWith(this.disposable);")]
    [TestCase("DisposableExtensions.DisposeWith(stream, this.disposable);")]
    public static void LocalDisposedWithExtensionBlockMember(string statement)
    {
        var code = LocalDisposedWith.AssertReplace("stream.DisposeWith(this.disposable);", statement);
        RoslynAssert.Valid(Analyzer, ExtensionBlockDisposeWith, code);
    }

    [TestCase("stream.DisposeWith(this.disposable);")]
    [TestCase("DisposableExtensions.DisposeWith(stream, this.disposable);")]
    public static void LocalDisposedWithExtensionMethod(string statement)
    {
        var code = LocalDisposedWith.AssertReplace("stream.DisposeWith(this.disposable);", statement);
        RoslynAssert.Valid(Analyzer, ExtensionMethodDisposeWith, code);
    }

    [TestCase("System.Reactive.Disposables.Fluent", "stream.DisposeWith(this.disposable);")]
    [TestCase("System.Reactive.Disposables.Fluent", "DisposableExtensions.DisposeWith(stream, this.disposable);")]
    [TestCase("System.Reactive.Disposables", "stream.DisposeWith(this.disposable);")]
    [TestCase("System.Reactive.Disposables", "DisposableMixins.DisposeWith(stream, this.disposable);")]
    public static void LocalDisposedWithReactive(string namespaceName, string statement)
    {
        var code = LocalDisposedWith.AssertReplace("using System.IO;", $"using System.IO;\r\n    using {namespaceName};")
                                    .AssertReplace("stream.DisposeWith(this.disposable);", statement);
        RoslynAssert.Valid(Analyzer, code);
    }

    // ReactiveUI 28 declares DisposeWith in an extension block of ReactiveUI.Primitives.LinqExtensions.
    [TestCase("stream.DisposeWith(this.disposable);")]
    [TestCase("LinqExtensions.DisposeWith(stream, this.disposable);")]
    public static void LocalDisposedWithReactiveUi(string statement)
    {
        var code = LocalDisposedWith.AssertReplace("using System.IO;", "using System.IO;\r\n    using ReactiveUI.Primitives;")
                                    .AssertReplace("System.Reactive.Disposables.CompositeDisposable", "ReactiveUI.Primitives.Disposables.MultipleDisposable")
                                    .AssertReplace("stream.DisposeWith(this.disposable);", statement);
        RoslynAssert.Valid(Analyzer, code);
    }

    [Test]
    public static void LocalAssignedWithReactiveUiDisposeWith()
    {
        var code = @"
namespace N
{
    using System;
    using System.IO;
    using ReactiveUI.Primitives;
    using ReactiveUI.Primitives.Disposables;

    public sealed class C : IDisposable
    {
        private readonly MultipleDisposable disposable = new();

        public C()
        {
            var stream = File.OpenRead(string.Empty).DisposeWith(this.disposable);
        }

        public void Dispose()
        {
            this.disposable.Dispose();
        }
    }
}";

        RoslynAssert.Valid(Analyzer, code);
    }

    [Test]
    public static void LocalAssignedWithExtensionBlockMemberDisposeWith()
    {
        var code = @"
namespace N
{
    using System;
    using System.IO;

    public sealed class C : IDisposable
    {
        private readonly System.Reactive.Disposables.CompositeDisposable disposable = new();

        public C()
        {
            var stream = File.OpenRead(string.Empty).DisposeWith(this.disposable);
        }

        public void Dispose()
        {
            this.disposable.Dispose();
        }
    }
}";

        RoslynAssert.Valid(Analyzer, ExtensionBlockDisposeWith, code);
    }
}
