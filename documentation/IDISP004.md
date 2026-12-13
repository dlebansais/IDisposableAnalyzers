# IDISP004
## Don't ignore created IDisposable

| Topic    | Value
| :--      | :--
| Id       | IDISP004
| Severity | Warning
| Enabled  | True
| Category | IDisposableAnalyzers.Correctness
| Code     | [CreationAnalyzer](https://github.com/dlebansais/IDisposableAnalyzers/blob/master/IDisposableAnalyzers/Analyzers/CreationAnalyzer.cs)

## Description

Don't ignore created IDisposable.

## Motivation

In the following code the file is opened but not closed.

```c#
public sealed class Foo
{
    public Foo()
    {
        File.OpenRead("file.txt");
    }
}
```

## How to fix violations

Assign the value to a field or property or use it in a using if it is a temporary value.


In the following code the file is opened but not closed.

```c#
public sealed class Foo
{
    public Foo()
    {
        using(var file = File.OpenRead("file.txt"))
        {
            ...
        }
    }
}
```

## Close

The `Close` method of `Stream`, `TextReader`, `TextWriter`, `BinaryReader`, `BinaryWriter` and the types derived from them does the same as `Dispose`.

```c#
File.Create("file.txt").Close(); // Not reported.
```

## A value given to a collection, a channel or a task

A value that is added to a collection, or given to `PriorityQueue<TElement, TPriority>.Enqueue`, `ChannelWriter<T>.WriteAsync`, `ChannelWriter<T>.TryWrite`, `TaskCompletionSource<T>.SetResult` or `TaskCompletionSource<T>.TrySetResult`, is not reported: the code that reads it there gets the value and disposes it. `List<T>.AddRange` stores the elements of its argument, and a `KeyValuePair<TKey, TValue>` gives access to its value like a tuple.

```c#
source.SetResult(File.OpenRead(fileName)); // Not reported.
return new KeyValuePair<string, Stream>(fileName, File.OpenRead(fileName)); // Not reported.
```

## IAsyncDisposable

A created value whose type implements only `IAsyncDisposable` is reported too. The code fix adds `await using` in an async function, and is not offered in a method that is not async.

## CancellationToken.Register

The `CancellationTokenRegistration` returned by `CancellationToken.Register` or `CancellationToken.UnsafeRegister` keeps the callback alive as long as the token, so it is a created value that must be disposed.
It is not reported when the token never cancels (`CancellationToken.None`, `default(CancellationToken)`) or is the `Token` of a local `CancellationTokenSource` that the method disposes and does not return or store, directly or through a local copy of the token that is not assigned again: the registration is released with the source.

```c#
using var cts = new CancellationTokenSource();
_ = cts.Token.Register(OnCancel); // Not reported.

using var registration = token.Register(OnCancel); // A token from elsewhere: dispose the registration.
```

## Tasks

The value of a created task is followed through `ValueTask<T>.AsTask`, `Task.WhenAll` and `ContinueWith`.

- The values of the tasks passed to `Task.WhenAll<T>` are reported when the array it returns is not used, or when only a property such as `Length` is. What is done with each element is not checked.
- The value of `task` in `task.ContinueWith(t => ...)` is reported when the lambda does not dispose, store or return it.
- A task passed to `Task.WhenAny` is reported: the values of the tasks that complete later are lost.

```c#
var streams = await Task.WhenAll(client.GetStreamAsync(a), client.GetStreamAsync(b)); // Not reported.
foreach (var stream in streams)
{
    stream.Dispose();
}

await Task.WhenAll(client.GetStreamAsync(a), client.GetStreamAsync(b)); // Reported.
var first = await Task.WhenAny(client.GetStreamAsync(a), client.GetStreamAsync(b)); // Reported.
```

## NSubstitute

A call that configures or checks a substitute of [NSubstitute](https://nsubstitute.github.io/) creates nothing, so it is not reported.

```c#
factory.Create().Returns(disposable); // Not reported.
factory.Received(1).Create(); // Not reported.
Received.InOrder(() => { factory.Create(); }); // Not reported.
```

<!-- start generated config severity -->
## Configure severity

### Via ruleset file.

Configure the severity per project, for more info see [MSDN](https://msdn.microsoft.com/en-us/library/dd264949.aspx).

### Via #pragma directive.
```C#
#pragma warning disable IDISP004 // Don't ignore created IDisposable
Code violating the rule here
#pragma warning restore IDISP004 // Don't ignore created IDisposable
```

Or put this at the top of the file to disable all instances.
```C#
#pragma warning disable IDISP004 // Don't ignore created IDisposable
```

### Via attribute `[SuppressMessage]`.

```C#
[System.Diagnostics.CodeAnalysis.SuppressMessage("IDisposableAnalyzers.Correctness", 
    "IDISP004:Don't ignore created IDisposable", 
    Justification = "Reason...")]
```
<!-- end generated config severity -->
