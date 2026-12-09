# IDISP012
## Property should not return created disposable

| Topic    | Value
| :--      | :--
| Id       | IDISP012
| Severity | Warning
| Enabled  | True
| Category | IDisposableAnalyzers.Correctness
| Code     | [ReturnValueAnalyzer](https://github.com/DotNetAnalyzers/IDisposableAnalyzers/blob/master/IDisposableAnalyzers/Analyzers/ReturnValueAnalyzer.cs)

## Description

Property should not return created disposable.

## Motivation

A property or an indexer reads like a field: callers expect to get the same instance each time, and do not expect to own it. When the getter creates a new disposable on every call, each read leaks an instance that nobody disposes.

```cs
public Stream Stream => File.OpenRead(this.fileName);

public Stream this[string fileName] => File.OpenRead(fileName);
```

The rule checks block-bodied and expression-bodied getters of properties and indexers, including partial ones.

## How to fix violations

Make it a method, so that callers see that they create an instance and must dispose it:

```cs
public Stream OpenRead() => File.OpenRead(this.fileName);
```

Or create the instance once, store it in a member that the containing type disposes, and return the stored instance:

```cs
public sealed class C(string fileName) : IDisposable
{
    private readonly Stream stream = File.OpenRead(fileName);

    public Stream Stream => this.stream;

    public void Dispose() => this.stream.Dispose();
}
```

A property that returns a factory, such as a `Func<Stream>`, is not reported: the caller who invokes it owns the result.

<!-- start generated config severity -->
## Configure severity

### Via ruleset file.

Configure the severity per project, for more info see [MSDN](https://msdn.microsoft.com/en-us/library/dd264949.aspx).

### Via #pragma directive.
```C#
#pragma warning disable IDISP012 // Property should not return created disposable
Code violating the rule here
#pragma warning restore IDISP012 // Property should not return created disposable
```

Or put this at the top of the file to disable all instances.
```C#
#pragma warning disable IDISP012 // Property should not return created disposable
```

### Via attribute `[SuppressMessage]`.

```C#
[System.Diagnostics.CodeAnalysis.SuppressMessage("IDisposableAnalyzers.Correctness", 
    "IDISP012:Property should not return created disposable", 
    Justification = "Reason...")]
```
<!-- end generated config severity -->