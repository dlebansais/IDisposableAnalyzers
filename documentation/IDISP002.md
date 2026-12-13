# IDISP002
## Dispose member

| Topic    | Value
| :--      | :--
| Id       | IDISP002
| Severity | Warning
| Enabled  | True
| Category | IDisposableAnalyzers.Correctness
| Code     | [FieldAndPropertyDeclarationAnalyzer](https://github.com/dlebansais/IDisposableAnalyzers/blob/master/IDisposableAnalyzers/Analyzers/FieldAndPropertyDeclarationAnalyzer.cs)

## Description

Dispose the member as it is assigned with a created `IDisposable`.

## Motivation

In the example below the file will be left open.

```c#
public class Foo
{
    private FileStream stream = File.OpenRead("file.txt");
}
```

## How to fix violations

Implement `IDisposable` and dispose the member.

```c#
public sealed class Foo : IDisposable
{
    private FileStream stream = File.OpenRead("file.txt");

    public void Dispose()
    {
        this.stream.Dispose();
    }
}
```

## Ownership transfer

A value that the type acquires, such as a constructor parameter with the `[AcquireOwnership]` attribute, is handled like a value it creates. An auto-property with the attribute is reported itself, and a parameter of a primary constructor is reported when the members of the type use it or when the compiler declares a property for it. See [Ownership transfer](OwnershipTransfer.md).

## IAsyncDisposable

A member whose type implements only `IAsyncDisposable` is disposable too. Implement `IAsyncDisposable` and dispose it in `DisposeAsync`. A member declared as `object` is handled the same way when every disposable value assigned to it implements only `IAsyncDisposable`: the code fix writes `await ((IAsyncDisposable)this.member).DisposeAsync().ConfigureAwait(false);`.
In a type that implements both `IDisposable` and `IAsyncDisposable`, such a member is disposed in `DisposeAsync` only, as in the [recommended pattern](https://learn.microsoft.com/dotnet/standard/garbage-collection/implementing-disposeasync#implement-both-dispose-and-async-dispose-patterns): it cannot be disposed in `Dispose` without blocking. A member that implements `IDisposable` must still be disposed in `Dispose`.
The code fix writes `await this.member.DisposeAsync().ConfigureAwait(false);` in `DisposeAsync`. It is not offered when the type has only a synchronous `Dispose`.

In a type derived from one that implements `IAsyncDisposable`, such a member is disposed in an override of `DisposeAsyncCore`, which `DisposeAsync` of the base type calls. When the type has an override that does not dispose the member, the rule reports it and the code fix adds the call to the override. If the base type also implements `IDisposable`, a member that implements `IDisposable` must still be disposed in an override of `Dispose(bool)`.

```c#
public sealed class Foo : IAsyncDisposable
{
    private readonly AsyncConnection connection = new AsyncConnection();

    public async ValueTask DisposeAsync()
    {
        await this.connection.DisposeAsync().ConfigureAwait(false);
    }
}
```

In a test class, such a member assigned in a setup method is disposed in the matching cleanup method, with NUnit or MSTest. The code fix adds the awaited call, checking for `null` first when the member may be null. A `void` cleanup method becomes `async Task`, unless it is virtual, implements an interface or is called elsewhere: then no fix is offered. When there is no cleanup method, the code fix creates an `async Task` `TearDown` or `OneTimeTearDown`.

```c#
public class Tests
{
    private AsyncConnection? connection;

    [SetUp]
    public void SetUp()
    {
        this.connection = new AsyncConnection();
    }

    [TearDown]
    public async Task TearDown()
    {
        if (this.connection is not null)
        {
            await this.connection.DisposeAsync().ConfigureAwait(false);
        }
    }
}
```

<!-- start generated config severity -->
## Configure severity

### Via ruleset file.

Configure the severity per project, for more info see [MSDN](https://msdn.microsoft.com/en-us/library/dd264949.aspx).

### Via #pragma directive.
```C#
#pragma warning disable IDISP002 // Dispose member
Code violating the rule here
#pragma warning restore IDISP002 // Dispose member
```

Or put this at the top of the file to disable all instances.
```C#
#pragma warning disable IDISP002 // Dispose member
```

### Via attribute `[SuppressMessage]`.

```C#
[System.Diagnostics.CodeAnalysis.SuppressMessage("IDisposableAnalyzers.Correctness", 
    "IDISP002:Dispose member", 
    Justification = "Reason...")]
```
<!-- end generated config severity -->