# IDISP006
## Implement IDisposable

| Topic    | Value
| :--      | :--
| Id       | IDISP006
| Severity | Warning
| Enabled  | True
| Category | IDisposableAnalyzers.Correctness
| Code     | [FieldAndPropertyDeclarationAnalyzer](https://github.com/DotNetAnalyzers/IDisposableAnalyzers/blob/master/IDisposableAnalyzers/Analyzers/FieldAndPropertyDeclarationAnalyzer.cs)

## Description

The member is assigned with a created `IDisposable`s within the type. Implement IDisposable and dispose it. When the member implements only `IAsyncDisposable`, implement `IAsyncDisposable` and dispose it in `DisposeAsync`.

## Motivation

The type creates IDisposable(s) and assigns it to a member. Hence it must implement IDisposable and dispose the member.

## How to fix violations

Use the code fixes or manually implement `IDisposable`

## IAsyncDisposable

A member whose type implements only `IAsyncDisposable` is reported too, with the message `Implement IAsyncDisposable`: implement `IAsyncDisposable` and dispose the member in `DisposeAsync`. A type that already has a `DisposeAsync` method is not reported, IDISP002 reports a member it does not dispose. The code fix that implements `IDisposable` is not offered for such a member.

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