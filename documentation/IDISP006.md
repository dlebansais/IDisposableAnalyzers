# IDISP006
## Implement IDisposable

| Topic    | Value
| :--      | :--
| Id       | IDISP006
| Severity | Warning
| Enabled  | True
| Category | IDisposableAnalyzers.Correctness
| Code     | [FieldAndPropertyDeclarationAnalyzer](https://github.com/dlebansais/IDisposableAnalyzers/blob/master/IDisposableAnalyzers/Analyzers/FieldAndPropertyDeclarationAnalyzer.cs)

## Description

The member is assigned with a created `IDisposable`s within the type. Implement IDisposable and dispose it. When the member implements only `IAsyncDisposable`, implement `IAsyncDisposable` and dispose it in `DisposeAsync`.

## Motivation

The type creates IDisposable(s) and assigns it to a member. Hence it must implement IDisposable and dispose the member.

## How to fix violations

Use the code fixes or manually implement `IDisposable`

## Test classes

A test class does not need to implement `IDisposable` when a method that the test framework calls disposes the member:

* For a member assigned in a setup method, the matching cleanup method: `[TearDown]` for `[SetUp]` and `[OneTimeTearDown]` for `[OneTimeSetUp]` with NUnit, `[TestCleanup]` for `[TestInitialize]` with MSTest, `DisposeAsync` for `InitializeAsync` of `IAsyncLifetime` with xUnit. The cleanup method can set the member to null after disposing it.
* For a member assigned in its declaration or in a constructor, a cleanup method that is called once for each instance: `[OneTimeTearDown]`, `[TestCleanup]`, or `DisposeAsync` of `IAsyncLifetime`. A `[TearDown]` method is not enough, because NUnit shares the instance between the tests by default.

```c#
public class Tests : IAsyncLifetime
{
    private FileStream? stream;

    public Task InitializeAsync()
    {
        this.stream = File.OpenRead("file.txt");
        return Task.CompletedTask;
    }

    public Task DisposeAsync()
    {
        this.stream?.Dispose();
        return Task.CompletedTask;
    }
}
```

## Ownership transfer

A value that the type acquires, such as a constructor parameter with the `[AcquireOwnership]` attribute, is handled like a value it creates. An auto-property with the attribute is reported itself, and a parameter of a primary constructor is reported when the members of the type use it or when the compiler declares a property for it. See [Ownership transfer](OwnershipTransfer.md).

## IAsyncDisposable

A member whose type implements only `IAsyncDisposable` is reported too, with the message `Implement IAsyncDisposable`: implement `IAsyncDisposable` and dispose the member in `DisposeAsync`. A type that already has a `DisposeAsync` method is not reported, IDISP002 reports a member it does not dispose. It is the same for a type that overrides `DisposeAsyncCore`, when `DisposeAsync` of its base type calls it. The code fix that implements `IDisposable` is not offered for such a member.

A member declared with a type that is not disposable, such as `object`, is treated the same way when every disposable value assigned to it implements only `IAsyncDisposable`. When some values implement `IDisposable`, the member is treated as an `IDisposable`.

<!-- start generated config severity -->
## Configure severity

### Via ruleset file.

Configure the severity per project, for more info see [MSDN](https://msdn.microsoft.com/en-us/library/dd264949.aspx).

### Via #pragma directive.
```C#
#pragma warning disable IDISP006 // Implement IDisposable
Code violating the rule here
#pragma warning restore IDISP006 // Implement IDisposable
```

Or put this at the top of the file to disable all instances.
```C#
#pragma warning disable IDISP006 // Implement IDisposable
```

### Via attribute `[SuppressMessage]`.

```C#
[System.Diagnostics.CodeAnalysis.SuppressMessage("IDisposableAnalyzers.Correctness", 
    "IDISP006:Implement IDisposable", 
    Justification = "Reason...")]
```
<!-- end generated config severity -->