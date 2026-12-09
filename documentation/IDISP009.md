# IDISP009
## Add IDisposable interface

| Topic    | Value
| :--      | :--
| Id       | IDISP009
| Severity | Warning
| Enabled  | True
| Category | IDisposableAnalyzers.Correctness
| Code     | [DisposeMethodAnalyzer](https://github.com/DotNetAnalyzers/IDisposableAnalyzers/blob/master/IDisposableAnalyzers/Analyzers/DisposeMethodAnalyzer.cs)

## Description

The type has a Dispose method but does not implement `IDisposable`.

## Motivation

A public `Dispose()` method tells readers that the type owns resources, but without the `IDisposable` interface, `using` statements, dependency injection containers and the other rules of this package do not see it, and callers can forget to call it.

```cs
public class C
{
    private readonly Stream stream = File.OpenRead("file.txt");

    public void Dispose() => this.stream.Dispose();
}
```

The rule checks a public, non-static `void Dispose()` method with no parameters. It does not report a method that has attributes, an explicit interface implementation, a method that implements the `Dispose` of another interface, a method declared in a C# 14 extension block, or a `ref struct`, which uses the `Dispose` pattern without the interface.

## How to fix violations

Add `IDisposable` to the base list of the type. The code fix does it.

```cs
public class C : IDisposable
{
    private readonly Stream stream = File.OpenRead("file.txt");

    public void Dispose() => this.stream.Dispose();
}
```

If the method does not release resources, rename it.

<!-- start generated config severity -->
## Configure severity

### Via ruleset file.

Configure the severity per project, for more info see [MSDN](https://msdn.microsoft.com/en-us/library/dd264949.aspx).

### Via #pragma directive.
```C#
#pragma warning disable IDISP009 // Add IDisposable interface
Code violating the rule here
#pragma warning restore IDISP009 // Add IDisposable interface
```

Or put this at the top of the file to disable all instances.
```C#
#pragma warning disable IDISP009 // Add IDisposable interface
```

### Via attribute `[SuppressMessage]`.

```C#
[System.Diagnostics.CodeAnalysis.SuppressMessage("IDisposableAnalyzers.Correctness", 
    "IDISP009:Add IDisposable interface", 
    Justification = "Reason...")]
```
<!-- end generated config severity -->