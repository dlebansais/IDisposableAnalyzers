# IDISP027
## Fix the ownership transfer configuration

| Topic    | Value
| :--      | :--
| Id       | IDISP027
| Severity | Warning
| Enabled  | True
| Category | IDisposableAnalyzers.Correctness
| Code     | [OwnershipTransferConfigurationAnalyzer](https://github.com/dlebansais/IDisposableAnalyzers/blob/master/IDisposableAnalyzers/Analyzers/OwnershipTransferConfigurationAnalyzer.cs)


## Description

The IDisposableAnalyzers.json file is not valid JSON, has an invalid entry, or names an assembly that does not contain the constructor or method of an entry.

## Motivation

The `IDisposableAnalyzers.json` file declares the constructors and methods that take ownership of a disposable passed to them, see [Ownership transfer](OwnershipTransfer.md). An entry that cannot be read is ignored, and the warnings it should remove stay, so the problem is reported in the file itself.

## How to fix violations

Fix the file as the message says:

* When the file is not valid JSON, the message gives the first problem found and the warning is at its position. Comments and trailing commas are accepted.
* When an entry is not an object, has no `symbol`, `type`, `namespace` or `assembly`, or has a value of the wrong type, fix that entry. `parameter` is an integer, the other properties are strings.
* When the constructor or method of an entry is in another assembly than `assembly`, write the name of that assembly. The entry is applied until then, as it was in the first version of this feature, which did not check `assembly`.

The format of the file is described in [Ownership transfer](OwnershipTransfer.md#configuration-file).

<!-- start generated config severity -->
## Configure severity

### Via ruleset file.

Configure the severity per project, for more info see [MSDN](https://msdn.microsoft.com/en-us/library/dd264949.aspx).

### Via #pragma directive.
```C#
#pragma warning disable IDISP027 // Fix the ownership transfer configuration
Code violating the rule here
#pragma warning restore IDISP027 // Fix the ownership transfer configuration
```

Or put this at the top of the file to disable all instances.
```C#
#pragma warning disable IDISP027 // Fix the ownership transfer configuration
```

### Via attribute `[SuppressMessage]`.

```C#
[System.Diagnostics.CodeAnalysis.SuppressMessage("IDisposableAnalyzers.Correctness", 
    "IDISP027:Fix the ownership transfer configuration", 
    Justification = "Reason...")]
```
<!-- end generated config severity -->