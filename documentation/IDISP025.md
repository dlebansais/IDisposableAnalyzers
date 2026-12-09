# IDISP025
## Class with no virtual dispose method should be sealed

| Topic    | Value
| :--      | :--
| Id       | IDISP025
| Severity | Warning
| Enabled  | True
| Category | IDisposableAnalyzers.Correctness
| Code     | [ClassDeclarationAnalyzer](https://github.com/DotNetAnalyzers/IDisposableAnalyzers/blob/master/IDisposableAnalyzers/Analyzers/ClassDeclarationAnalyzer.cs)


## Description

Class with no virtual dispose method should be sealed.

## Motivation

A derived class of a disposable class must be able to release its own resources. When the base class has neither a `virtual` `Dispose` method nor a `protected virtual void Dispose(bool disposing)` method, a derived class cannot override disposal and can only hide `Dispose` with `new`, which is not called through the base type or the `IDisposable` interface.

```cs
public class C : IDisposable
{
    private readonly Stream stream = File.OpenRead("file.txt");

    public void Dispose() => this.stream.Dispose();
}
```

The rule checks classes and records that implement `IDisposable`, are not sealed or abstract, and have no `Dispose(bool)` method.

## How to fix violations

Seal the type. The code fix does it.

```cs
public sealed class C : IDisposable
{
    private readonly Stream stream = File.OpenRead("file.txt");

    public void Dispose() => this.stream.Dispose();
}
```

If the class is meant to be inherited, implement the dispose pattern instead, with a `protected virtual void Dispose(bool disposing)` method that derived classes override, or make `Dispose` virtual.

<!-- start generated config severity -->
## Configure severity

### Via ruleset file.

Configure the severity per project, for more info see [MSDN](https://msdn.microsoft.com/en-us/library/dd264949.aspx).

### Via #pragma directive.
```C#
#pragma warning disable IDISP025 // Class with no virtual dispose method should be sealed
Code violating the rule here
#pragma warning restore IDISP025 // Class with no virtual dispose method should be sealed
```

Or put this at the top of the file to disable all instances.
```C#
#pragma warning disable IDISP025 // Class with no virtual dispose method should be sealed
```

### Via attribute `[SuppressMessage]`.

```C#
[System.Diagnostics.CodeAnalysis.SuppressMessage("IDisposableAnalyzers.Correctness", 
    "IDISP025:Class with no virtual dispose method should be sealed", 
    Justification = "Reason...")]
```
<!-- end generated config severity -->