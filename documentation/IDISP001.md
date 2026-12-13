# IDISP001
## Dispose created

| Topic    | Value
| :--      | :--
| Id       | IDISP001
| Severity | Warning
| Enabled  | True
| Category | IDisposableAnalyzers.Correctness
| Code     | [ArgumentAnalyzer](https://github.com/dlebansais/IDisposableAnalyzers/blob/master/IDisposableAnalyzers/Analyzers/ArgumentAnalyzer.cs)
|          | [AssignmentAnalyzer](https://github.com/dlebansais/IDisposableAnalyzers/blob/master/IDisposableAnalyzers/Analyzers/AssignmentAnalyzer.cs)
|          | [LocalDeclarationAnalyzer](https://github.com/dlebansais/IDisposableAnalyzers/blob/master/IDisposableAnalyzers/Analyzers/LocalDeclarationAnalyzer.cs)

## Description

When you create an instance of a type that implements `IDisposable` you are responsible for disposing it.
This rule will warn even if you have an explicit dispose call and try finally.
The reason for not filtering out those cases is that using reads better.

## Motivation

The following example will leave the file open.
```c#
var reader = new StreamReader(fileName);
return reader.ReadLine();
```

## How to fix violations

```c#
using (var reader = new StreamReader(fileName))
{
    return reader.ReadLine();
}
```

The code fix that adds `using` is not offered when its result would be wrong:

- The local is assigned again, or passed by `ref` or `out`, after its declaration. A `using` local is read-only.
- The value is assigned to a local that is read outside the statements that the `using` statement would contain, such as after the `try` or `if` block.
- The value is returned, stored in a member or a collection, or given away, even in one branch only. Dispose it on the other paths instead.
- The value is an `out` or `ref` argument of a call that is not the condition of an `if` statement, as in `TryOpen(path, out var stream);`. Add `using (stream)` after the call.
- The type of the local is not disposable, such as `object`.
- The value is assigned with `??=`. The previous value, when there is one, can belong to the caller.

## Close

The `Close` method of `Stream`, `TextReader`, `TextWriter`, `BinaryReader`, `BinaryWriter` and the types derived from them does the same as `Dispose`, so a value that is closed is not reported. The `Close` method of other types, such as `DbConnection`, is not enough: a connection can be opened again.

```c#
var writer = new StreamWriter(fileName); // Not reported.
try
{
    writer.Write("text");
}
finally
{
    writer.Close();
}
```

## A second variable for the same instance

When a local that disposes the instance, returns it or gives it away is assigned to another variable, the other variable is not reported: the instance has an owner.

```c#
using var file = File.OpenRead(fileName);
Stream stream = file; // Not reported.
```

The first local is not reported either when it is assigned to another local that disposes the instance, returns it or gives it away later, before it gets another value.

```c#
FileStream? last = null;
foreach (var fileName in fileNames)
{
    var current = File.OpenRead(fileName); // Not reported.
    last?.Dispose();
    last = current;
}

return last;
```

## A value given to a collection, a channel or a task

A value that is added to a collection, or given to `PriorityQueue<TElement, TPriority>.Enqueue`, `ChannelWriter<T>.WriteAsync`, `ChannelWriter<T>.TryWrite`, `TaskCompletionSource<T>.SetResult` or `TaskCompletionSource<T>.TrySetResult`, is not reported: the code that reads it there gets the value and disposes it. `List<T>.AddRange` stores the elements of its argument, and a `KeyValuePair<TKey, TValue>` gives access to its value like a tuple.

```c#
var stream = File.OpenRead(fileName); // Not reported.
await channel.Writer.WriteAsync(stream);
```

## Null-coalescing assignment

A value that `??=` creates must be disposed too. Dispose it when it was created, not when the caller gave it.

```c#
public static void M(string path, Stream? stream = null)
{
    var isOwner = stream is null;
    stream ??= File.OpenRead(path); // Reported when nothing disposes the stream.
    try
    {
        stream.Flush();
    }
    finally
    {
        if (isOwner)
        {
            stream.Dispose();
        }
    }
}
```

## A value created in the condition of an if statement

When the condition creates the value, only the branch that runs when the value is created has to handle it. The other branch has nothing to dispose.

```c#
if (TryOpen(path, out var stream))
{
    using (stream) // Not reported.
    {
        return stream.ReadByte();
    }
}

return -1;
```

A method that returns `bool` is taken for one that creates the value when it returns `true`, and an assignment such as `(stream = Open()) != null` creates it when it is not null. With another operand, as in `if (TryOpen(path, out var stream) && stream.Length > 0)`, the branch may not run although the value is created, so the value must be disposed on the other path too.

## A value returned after a null check

When the condition of an `if` statement is false only if the local is null, the branch that does not run has nothing to dispose. This is so for `x is not null`, also when it is an operand of `||`. In the same way, with `if (x is null) { } else { }`, only the `else` branch has to dispose.

```c#
while (true)
{
    var stream = TryOpen(path); // Not reported: the stream is null when the loop continues.
    if (stream is not null || watch.ElapsedMilliseconds > 1000)
    {
        return stream;
    }

    Thread.Sleep(1);
}
```

With `&&`, as in `if (stream is not null && stream.Length > 0)`, the branch may not run although there is a value, so the value must be disposed on the other path too.

## A value given away in the condition of an if statement

The condition runs before both branches, so a value that it gives away does not have to be disposed in them. The value must still be disposed when the method can refuse it, which is how `Interlocked.CompareExchange` and the methods that return `bool` and are named `Add` or `Try...` are taken.

```c#
var next = new CancellationTokenSource(); // Not reported: the field has the instance, or it is disposed.
if (Interlocked.CompareExchange(ref this.source, next, null) is null)
{
    return;
}

next.Dispose();
```

## IAsyncDisposable

A type that implements only `IAsyncDisposable` is disposable too: dispose it with `await using` or `await x.DisposeAsync()`.
The code fix adds `await using` in an async function, and is not offered in a method that is not async.

```c#
await using var connection = new AsyncConnection();
await connection.SendAsync(message);
```

## CancellationToken.Register

The `CancellationTokenRegistration` returned by `CancellationToken.Register` or `CancellationToken.UnsafeRegister` keeps the callback alive as long as the token, so it is a created value that must be disposed.
It is not reported when the token never cancels (`CancellationToken.None`, `default(CancellationToken)`) or is the `Token` of a local `CancellationTokenSource` that the method disposes and does not return or store, directly or through a local copy of the token that is not assigned again: the registration is released with the source.

```c#
using var cts = new CancellationTokenSource();
_ = cts.Token.Register(OnCancel); // Not reported.

using var registration = token.Register(OnCancel); // A token from elsewhere: dispose the registration.
```

## Methods without a body

The analyzer cannot read the body of an interface, abstract or `extern` method, so the name of the method tells whether it creates the value it returns. A method whose name starts with the word `Create` or `Open` does.

```c#
public interface IFactory
{
    IDisposable Create(); // The caller must dispose the value.

    IDisposable Get(); // Not reported.
}

[DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
static extern SafeFileHandle CreateFileW(string name, ...); // The caller must dispose the value.
```

The value is also created when another method, such as an extension method or a private helper, returns the result of the call. When the method returns a tuple, each disposable element is created.

A method of a library has no body either. It is taken for one that creates the disposable it returns, with some exceptions, such as a name that starts with `Find` or with `GetOr`: `GetOrCreate`, `GetOrAdd` and the like return a value that a cache keeps.

A method that returns by reference, such as `ref T Get()`, is never taken for one that creates the value: it designates a variable that exists already.

A library method that returns its own type often returns a value that exists already, such as the instance it is called on, so it is not taken for one that creates it. The exception is a static method whose name starts with the word `Parse`, `Load` or `From`, such as `JsonDocument.Parse` and `Image.FromFile`.

```c#
var document = JsonDocument.Parse(json); // Reported: the document uses pooled memory, which Dispose gives back.
var process = Process.GetCurrentProcess(); // Not reported.
```

These methods of libraries are known not to give a value to dispose, so their result is not reported:

| Method | Reason
| :--    | :--
| `GetDbConnection` and `GetDbTransaction` of Entity Framework Core | The `DbContext` owns the connection, and the `IDbContextTransaction` owns the transaction.
| `IHttpClientFactory.CreateClient` | The factory owns the handler, so the client [does not have to be disposed](https://learn.microsoft.com/dotnet/core/extensions/httpclient-factory). Disposing it is not reported either.
| `JsonElement.EnumerateArray` and `JsonElement.EnumerateObject` | The result is a structure to enumerate, with nothing to release.

<!-- start generated config severity -->
## Configure severity

### Via ruleset file.

Configure the severity per project, for more info see [MSDN](https://msdn.microsoft.com/en-us/library/dd264949.aspx).

### Via #pragma directive.
```C#
#pragma warning disable IDISP001 // Dispose created
Code violating the rule here
#pragma warning restore IDISP001 // Dispose created
```

Or put this at the top of the file to disable all instances.
```C#
#pragma warning disable IDISP001 // Dispose created
```

### Via attribute `[SuppressMessage]`.

```C#
[System.Diagnostics.CodeAnalysis.SuppressMessage("IDisposableAnalyzers.Correctness", 
    "IDISP001:Dispose created", 
    Justification = "Reason...")]
```
<!-- end generated config severity -->