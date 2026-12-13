# IDISP010
## Call base.Dispose(disposing)

| Topic    | Value
| :--      | :--
| Id       | IDISP010
| Severity | Warning
| Enabled  | True
| Category | IDisposableAnalyzers.Correctness
| Code     | [DisposeMethodAnalyzer](https://github.com/dlebansais/IDisposableAnalyzers/blob/master/IDisposableAnalyzers/Analyzers/DisposeMethodAnalyzer.cs)

## Description

Call base.Dispose(disposing).

## Motivation

An override of `Dispose()` or `Dispose(bool)` that does not call the base method skips the cleanup of the base class, so the resources it owns are never released.

```cs
public class Derived : Base
{
    private readonly Stream stream = File.OpenRead("file.txt");

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            this.stream.Dispose();
        }
    }
}
```

The rule always reports an override of a method declared in a compiled assembly, since its body cannot be checked. When the base class is declared in source, it reports the override only if the base method disposes members that the override does not dispose. An abstract override is not reported, because it has no body to call the base method from.

## How to fix violations

Call the base method, passing the same `disposing` argument for `Dispose(bool)`. The code fix adds the call.

```cs
protected override void Dispose(bool disposing)
{
    if (disposing)
    {
        this.stream.Dispose();
    }

    base.Dispose(disposing);
}
```

<!-- start generated config severity -->
## Configure severity

### Via ruleset file.

Configure the severity per project, for more info see [MSDN](https://msdn.microsoft.com/en-us/library/dd264949.aspx).

### Via #pragma directive.
```C#
#pragma warning disable IDISP010 // Call base.Dispose(disposing)
Code violating the rule here
#pragma warning restore IDISP010 // Call base.Dispose(disposing)
```

Or put this at the top of the file to disable all instances.
```C#
#pragma warning disable IDISP010 // Call base.Dispose(disposing)
```

### Via attribute `[SuppressMessage]`.

```C#
[System.Diagnostics.CodeAnalysis.SuppressMessage("IDisposableAnalyzers.Correctness", 
    "IDISP010:Call base.Dispose(disposing)", 
    Justification = "Reason...")]
```
<!-- end generated config severity -->