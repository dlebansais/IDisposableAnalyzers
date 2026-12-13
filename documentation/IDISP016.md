# IDISP016
## Don't use disposed instance

| Topic    | Value
| :--      | :--
| Id       | IDISP016
| Severity | Warning
| Enabled  | True
| Category | IDisposableAnalyzers.Correctness
| Code     | [DisposeCallAnalyzer](https://github.com/dlebansais/IDisposableAnalyzers/blob/master/IDisposableAnalyzers/Analyzers/DisposeCallAnalyzer.cs)

## Description

Don't use disposed instance.

## Motivation

Touching a disposed instance is often a bug as it should throw `ObjectDisposedException`.

```cs
namespace N
{
    using System.IO;

    public sealed class Foo
    {
        public void Bar()
        {
            var stream = File.OpenRead(string.Empty);
            stream.Dispose();
            var b = stream.ReadByte();
        }
    }
}
```

## How to fix violations

Dispose after last usage.

## Try and catch

A use in a `catch` clause is not reported when nothing can throw after the value is disposed in the `try` block. A `catch` clause that only compares the value with `null` or disposes it again is not reported either.

```cs
public FileStream? M(string fileName)
{
    FileStream? stream = null;
    try
    {
        stream = File.OpenRead(fileName);
        if (stream.Length == 0)
        {
            stream.Dispose();
            return null;
        }

        return stream;
    }
    catch (IOException)
    {
        stream?.Dispose();
        return null;
    }
}
```

## Ownership transfer

Locals and the parameters that acquire ownership, for example with the `[AcquireOwnership]` attribute, are checked. Disposing another parameter is reported by [IDISP007](IDISP007.md). See [Ownership transfer](OwnershipTransfer.md).

<!-- start generated config severity -->
## Configure severity

### Via ruleset file.

Configure the severity per project, for more info see [MSDN](https://msdn.microsoft.com/en-us/library/dd264949.aspx).

### Via #pragma directive.
```C#
#pragma warning disable IDISP016 // Don't use disposed instance
Code violating the rule here
#pragma warning restore IDISP016 // Don't use disposed instance
```

Or put this at the top of the file to disable all instances.
```C#
#pragma warning disable IDISP016 // Don't use disposed instance
```

### Via attribute `[SuppressMessage]`.

```C#
[System.Diagnostics.CodeAnalysis.SuppressMessage("IDisposableAnalyzers.Correctness", 
    "IDISP016:Don't use disposed instance", 
    Justification = "Reason...")]
```
<!-- end generated config severity -->