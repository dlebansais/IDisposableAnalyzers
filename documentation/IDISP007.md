# IDISP007
## Don't dispose injected

| Topic    | Value
| :--      | :--
| Id       | IDISP007
| Severity | Warning
| Enabled  | True
| Category | IDisposableAnalyzers.Correctness
| Code     | [DisposeCallAnalyzer](https://github.com/dlebansais/IDisposableAnalyzers/blob/master/IDisposableAnalyzers/Analyzers/DisposeCallAnalyzer.cs)
|          | [LocalDeclarationAnalyzer](https://github.com/dlebansais/IDisposableAnalyzers/blob/master/IDisposableAnalyzers/Analyzers/LocalDeclarationAnalyzer.cs)
|          | [UsingStatementAnalyzer](https://github.com/dlebansais/IDisposableAnalyzers/blob/master/IDisposableAnalyzers/Analyzers/UsingStatementAnalyzer.cs)

## Description

Don't dispose disposables you do not own.

## Motivation

Disposing `IDisposables` that you have not created and do not own can be a bug.

The value of a static property is shared, so it is not disposed by the code that reads it. The exception is a computed property declared in source that only returns values it creates and does not store, or `default`: each read gives a new value, and the reader disposes it. A static property of a library that returns a struct is not reported either, unless it has a setter or returns by reference: each reader has its own copy.

```C#
public static FileStream Shared { get; } = File.OpenRead("a"); // using (Shared) is reported.
public static FileStream Log => field ??= File.OpenRead("b"); // using (Log) is reported.
public static FileStream New => File.OpenRead("c"); // using (New) is not reported.
```

However, a static method can dispose a static field or property of its own type, with a call to `Dispose` or with `using (field)`, because the type manages the value.

When an implicit user-defined conversion creates the value, as in `using Number number = n;` where `n` is an `int`, the value belongs to the code that converts, and disposing it is not reported.

## How to fix violations

Don't dispose them.

If the method does own the instance passed to the parameter, tell the analyzers so: with the `[AcquireOwnership]` attribute on the parameter, with a `leaveOpen` or `disposeHandler` parameter for a constructor, or with an entry in the `IDisposableAnalyzers.json` configuration file for code you cannot change. When the method implements a member of an interface or overrides a method, declare it there instead: the declaration also applies to the implementations and overrides. See [Ownership transfer](OwnershipTransfer.md).

<!-- start generated config severity -->
## Configure severity

### Via ruleset file.

Configure the severity per project, for more info see [MSDN](https://msdn.microsoft.com/en-us/library/dd264949.aspx).

### Via #pragma directive.
```C#
#pragma warning disable IDISP007 // Don't dispose injected
Code violating the rule here
#pragma warning restore IDISP007 // Don't dispose injected
```

Or put this at the top of the file to disable all instances.
```C#
#pragma warning disable IDISP007 // Don't dispose injected
```

### Via attribute `[SuppressMessage]`.

```C#
[System.Diagnostics.CodeAnalysis.SuppressMessage("IDisposableAnalyzers.Correctness", 
    "IDISP007:Don't dispose injected", 
    Justification = "Reason...")]
```
<!-- end generated config severity -->