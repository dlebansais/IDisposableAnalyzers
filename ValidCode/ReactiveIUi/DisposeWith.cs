// ReSharper disable All
namespace ValidCode.ReactiveIUi;

using System;
using System.IO;
using ReactiveUI;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Disposables;

sealed class DisposeWith : IDisposable
{
    private readonly MultipleDisposable compositeDisposable = new();
    private readonly IDisposable disposable;

    public DisposeWith(IObservable<object> observable, IObserver<object> observer)
    {
        this.disposable = File.OpenRead(string.Empty).DisposeWith(this.compositeDisposable);
        observable.Subscribe(observer).DisposeWith(this.compositeDisposable);
        ReactiveCommand.Create(() => Console.WriteLine("Hi")).DisposeWith(this.compositeDisposable);
        var stream = File.OpenRead(string.Empty);
        stream.DisposeWith(this.compositeDisposable);
    }

    public void Dispose()
    {
        this.compositeDisposable.Dispose();
    }
}
