# IDISP001
## Dispose created

| Topic    | Value
| :--      | :--
| Id       | IDISP001
| Severity | Warning
| Enabled  | True
| Category | IDisposableAnalyzers.Correctness
| Code     | [ArgumentAnalyzer](https://github.com/DotNetAnalyzers/IDisposableAnalyzers/blob/master/IDisposableAnalyzers/Analyzers/ArgumentAnalyzer.cs)
|          | [AssignmentAnalyzer](https://github.com/DotNetAnalyzers/IDisposableAnalyzers/blob/master/IDisposableAnalyzers/Analyzers/AssignmentAnalyzer.cs)
|          | [LocalDeclarationAnalyzer](https://github.com/DotNetAnalyzers/IDisposableAnalyzers/blob/master/IDisposableAnalyzers/Analyzers/LocalDeclarationAnalyzer.cs)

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