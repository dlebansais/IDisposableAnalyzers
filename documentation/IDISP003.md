# IDISP003
## Dispose previous before re-assigning

| Topic    | Value
| :--      | :--
| Id       | IDISP003
| Severity | Warning
| Enabled  | True
| Category | IDisposableAnalyzers.Correctness
| Code     | [ArgumentAnalyzer](https://github.com/dlebansais/IDisposableAnalyzers/blob/master/IDisposableAnalyzers/Analyzers/ArgumentAnalyzer.cs)
|          | [AssignmentAnalyzer](https://github.com/dlebansais/IDisposableAnalyzers/blob/master/IDisposableAnalyzers/Analyzers/AssignmentAnalyzer.cs)

## Description

Dispose previous before re-assigning.

## Motivation

In the following example the old file will not be disposed when setting it to a new file in the `Update` method.

```c#
public sealed class Foo : IDisposable
{
    private FileStream stream = File.OpenRead("file.txt");

    public void Update(string fileName)
    {
        this.stream = File.OpenRead(fileName);
    }

    public void Dispose()
    {
        this.stream.Dispose();
    }
}
```

## How to fix violations

Dispose the old value before assigning a new value.

```c#
public sealed class Foo : IDisposable
{
    private FileStream stream = File.OpenRead("file.txt");

    public void Update(string fileName)
    {
        this.stream?.Dispose();
        this.stream = File.OpenRead(fileName);
    }

    public void Dispose()
    {
        this.stream.Dispose();
    }
}
```

The code fix writes the dispose call before the statement. It is not offered when the statement reads the old value before the assignment is done, as in `this.stream = File.OpenRead(this.stream.Name)`: create the new value in a local first.

## Previous value that is null

There is no diagnostic when a condition says that the member or local is null at the assignment, and nothing gives it a value in between:

* The assignment is in an `if (this.stream is null)` statement, also when it is nested in other `if`, `switch` or `try` statements, or in the `else` branch of `if (this.stream is not null)`.
* It follows `if (this.stream is not null)` with a block that returns or throws.
* It is in a `while` or `for` loop whose condition checks that the value is null. A `do` loop is accepted too for a local that has no value before the loop.
* The previous value is kept when it is not null, as in `this.stream = this.stream is null ? File.OpenRead(path) : this.stream`, or with `??` and `??=`.

```c#
FileStream? stream = null;
while (stream is null && retries-- > 0)
{
    stream = TryOpen(path);
}
```

The assignment is still reported when a loop that does not check the value is between the condition and the assignment, because it can run more than once.

## Test classes

There is no diagnostic for a member that a setup method assigns when the matching cleanup method disposes it, because the framework runs the cleanup method before the next call of the setup method. This is the case of `[SetUp]` and `[TearDown]`, `[OneTimeSetUp]` and `[OneTimeTearDown]` with NUnit, of `[TestInitialize]` and `[TestCleanup]`, `[ClassInitialize]` and `[ClassCleanup]` with MSTest, and of `InitializeAsync` and `DisposeAsync` of `IAsyncLifetime` with xUnit.

A member assigned in a method that the framework calls once for each instance, `[OneTimeSetUp]`, `[TestInitialize]` or `InitializeAsync`, can also be disposed in the `Dispose` or `DisposeAsync` method of the test class. This is not enough for `[SetUp]`, because NUnit calls it for each test of the same instance.

The cleanup method can set the member to null after disposing it, and the setup method can assign it in several branches, or in a private method that is called only there.

```c#
[SetUp]
public void SetUp() => this.stream = File.OpenRead("file.txt");

[TearDown]
public void TearDown()
{
    this.stream?.Dispose();
    this.stream = null;
}
```

An assignment in another method, such as a test, is reported.

## Previous value with another owner

There is no diagnostic when something else owns the previous value, because disposing it would break its new owner:

* The new value owns it, as in the following example. The rule is the same for each branch of a conditional or `switch` expression, where the result can also be the previous value itself.
* A statement that always runs before the assignment gave it away: it was passed to an owner such as a `StreamReader`, added to a collection, or assigned to a member.
* It was moved to a local, with a declaration, an assignment or a pattern such as `this.stream is { } old`, and the local is disposed, returned or given away.

```c#
Stream stream = File.OpenRead(path);
if (isCompressed)
{
    stream = new GZipStream(stream, CompressionMode.Decompress);
}

StreamReader reader = new StreamReader(stream);
stream = null;
```

```c#
public FileStream? Detach()
{
    FileStream? result = this.stream;
    this.stream = null;
    return result;
}
```

The previous value is still reported when it is not owned, such as with `leaveOpen: true`, or when it is given away in one branch only. When nothing disposes the new value, [IDISP001](IDISP001.md) is reported for it.

## Arguments passed by reference

An argument passed by `out` is reported like an assignment. For an argument passed by `ref` to a method declared in source, what the method does with its parameter is followed, also through the methods that it calls:

* There is no diagnostic when the method does not assign the parameter, when it assigns the parameter only if it is null, or when it first disposes the previous value or gives it away.
* When the method returns the previous value, as in `Swap(ref this.stream, other)`, the value is lost if the call does not use the result, and the argument is reported.
* A call to a method that disposes the value, and assigns nothing but null, is like a call to `Dispose`: an assignment after it is not reported.

```c#
public void Open(string fileName)
{
    Release(ref this.stream);
    this.stream = File.OpenRead(fileName);
}

private static void Release(ref FileStream? value)
{
    value?.Dispose();
    value = null;
}
```

The argument is still reported when the method cannot be followed, because it can assign any value: a method of a library, except `Volatile.Read` and `LazyInitializer.EnsureInitialized`, and an interface, abstract or virtual method.

## IAsyncDisposable

A member whose type implements only `IAsyncDisposable` is reported too. Dispose the old value with `await DisposeAsync()` before assigning a new value. The code fix, which writes a synchronous `Dispose`, is not offered for it.

## Ownership transfer

A parameter that acquires ownership, for example with the `[AcquireOwnership]` attribute, is handled like a local that was assigned a created disposable: assigning another value to it loses the instance it received. See [Ownership transfer](OwnershipTransfer.md).

<!-- start generated config severity -->
## Configure severity

### Via ruleset file.

Configure the severity per project, for more info see [MSDN](https://msdn.microsoft.com/en-us/library/dd264949.aspx).

### Via #pragma directive.
```C#
#pragma warning disable IDISP003 // Dispose previous before re-assigning
Code violating the rule here
#pragma warning restore IDISP003 // Dispose previous before re-assigning
```

Or put this at the top of the file to disable all instances.
```C#
#pragma warning disable IDISP003 // Dispose previous before re-assigning
```

### Via attribute `[SuppressMessage]`.

```C#
[System.Diagnostics.CodeAnalysis.SuppressMessage("IDisposableAnalyzers.Correctness", 
    "IDISP003:Dispose previous before re-assigning", 
    Justification = "Reason...")]
```
<!-- end generated config severity -->