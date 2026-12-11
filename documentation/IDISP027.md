# IDISP027
## Fix the ownership transfer declaration

| Topic    | Value
| :--      | :--
| Id       | IDISP027
| Severity | Warning
| Enabled  | True
| Category | IDisposableAnalyzers.Correctness
| Code     | [OwnershipTransferAnalyzer](https://github.com/dlebansais/IDisposableAnalyzers/blob/master/IDisposableAnalyzers/Analyzers/OwnershipTransferAnalyzer.cs)


## Description

The IDisposableAnalyzers.json file is not valid JSON, has an invalid entry, or names an assembly that does not contain the constructor or method of an entry; or the AcquireOwnership attribute or an entry is on an out or ref parameter, where it is ignored.

## Motivation

Ownership transfers are declared with the `AcquireOwnership` attribute or in the `IDisposableAnalyzers.json` file, see [Ownership transfer](OwnershipTransfer.md). A declaration that cannot be used is ignored, and the warnings it should change stay, so the problem is reported where the declaration is.

## How to fix violations

Fix the declaration as the message says.

In the `IDisposableAnalyzers.json` file:

* When the file is not valid JSON, the message gives the first problem found and the warning is at its position. Comments and trailing commas are accepted. Objects and arrays can be nested at most 64 levels deep.
* When an entry is not an object, has no `symbol`, `type`, `namespace` or `assembly`, or has a value of the wrong type, fix that entry. `parameter` is an integer, the other properties are strings.
* When the constructor or method of an entry is in another assembly than `assembly`, write the name of that assembly. The entry is applied until then, unless it is on an `out` or `ref` parameter, as it was in the first version of this feature, which did not check `assembly`.

The format of the file is described in [Ownership transfer](OwnershipTransfer.md#configuration-file).

On an `out` or `ref` parameter, remove the `AcquireOwnership` attribute, or the entry of the `IDisposableAnalyzers.json` file: the value of an `out` parameter goes to the caller, which acquires ownership of it anyway, and a `ref` parameter passes its value both ways.

<!-- start generated config severity -->
## Configure severity

### Via ruleset file.

Configure the severity per project, for more info see [MSDN](https://msdn.microsoft.com/en-us/library/dd264949.aspx).

### Via #pragma directive.
```C#
#pragma warning disable IDISP027 // Fix the ownership transfer declaration
Code violating the rule here
#pragma warning restore IDISP027 // Fix the ownership transfer declaration
```

Or put this at the top of the file to disable all instances.
```C#
#pragma warning disable IDISP027 // Fix the ownership transfer declaration
```

### Via attribute `[SuppressMessage]`.

```C#
[System.Diagnostics.CodeAnalysis.SuppressMessage("IDisposableAnalyzers.Correctness", 
    "IDISP027:Fix the ownership transfer declaration", 
    Justification = "Reason...")]
```
<!-- end generated config severity -->