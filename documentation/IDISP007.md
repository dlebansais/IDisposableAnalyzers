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