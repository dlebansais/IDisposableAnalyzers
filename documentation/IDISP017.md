# IDISP017
## Prefer using

| Topic    | Value
| :--      | :--
| Id       | IDISP017
| Severity | Warning
| Enabled  | True
| Category | IDisposableAnalyzers.Correctness
| Code     | [DisposeCallAnalyzer](https://github.com/dlebansais/IDisposableAnalyzers/blob/master/IDisposableAnalyzers/Analyzers/DisposeCallAnalyzer.cs)

## Description

Prefer using.

## Motivation

```cs
namespace N
{
    using System.IO;

    public sealed class Foo
    {
        public void Bar()
        {
            var stream = File.OpenRead(string.Empty)
            var b = stream.ReadByte();
            stream.Dispose();
        }
    }
}
```

Prefer using in the code above. It is cleaner than adding try-finally. The code above will not dispose the file if the read fails.

The rule also applies to an awaited `DisposeAsync()` call, with or without `ConfigureAwait`, under the same conditions:

```cs
public async Task Bar()
{
    var stream = File.OpenRead(string.Empty);
    var b = stream.ReadByte();
    await stream.DisposeAsync().ConfigureAwait(false);
}
```

A local that is already declared with `using` is not reported. Disposing it early is deliberate, and disposing it again at the end of the block is harmless. [IDISP016](IDISP016.md) still reports a use after the early `Dispose()`.

```cs
using var server = new Server();
using var client = new Client(server);

server.Dispose(); // Not reported.

client.Send();
```

A local is not reported either when a method can have accepted it, because `using` would dispose the instance that the method keeps. This is the case when the local is an argument of a method with no body to read, such as an interface method, a library method or a delegate, and the method is left when the result is `true`:

```cs
var stream = File.OpenRead(path);
if (pool.TryReturn(stream))
{
    return;
}

stream.Dispose(); // Not reported.
```

With `if (!pool.TryReturn(stream)) { return; }` it is reported, because the instance is then lost when the method returns.

## How to fix violations

```cs
namespace N
{
    using System.IO;

    public sealed class Foo
    {
        public void Bar()
        {
            using (var stream = File.OpenRead(string.Empty))
            {
                var b = stream.ReadByte();
            }
        }
    }
}
```

For an awaited `DisposeAsync()` call, use `await using`:

```cs
public async Task Bar()
{
    await using (var stream = File.OpenRead(string.Empty))
    {
        var b = stream.ReadByte();
    }
}
```

When the call uses `ConfigureAwait`, keep it by disposing the configured local. The local stays declared before the statement:

```cs
public async Task Bar()
{
    var stream = File.OpenRead(string.Empty);
    await using (stream.ConfigureAwait(false))
    {
        var b = stream.ReadByte();
    }
}
```

The code fix writes these forms. It adds `using System.Threading.Tasks;` when the `ConfigureAwait` extension method of `IAsyncDisposable` is not in scope.

The fix keeps the comments and the directives of the statements it replaces. It is not offered when an `#if` contains only the declaration or only the dispose call, because the value is then not disposed the same way in all configurations.

<!-- start generated config severity -->
## Configure severity

### Via ruleset file.

Configure the severity per project, for more info see [MSDN](https://msdn.microsoft.com/en-us/library/dd264949.aspx).

### Via #pragma directive.
```C#
#pragma warning disable IDISP017 // Prefer using
Code violating the rule here
#pragma warning restore IDISP017 // Prefer using
```

Or put this at the top of the file to disable all instances.
```C#
#pragma warning disable IDISP017 // Prefer using
```

### Via attribute `[SuppressMessage]`.

```C#
[System.Diagnostics.CodeAnalysis.SuppressMessage("IDisposableAnalyzers.Correctness", 
    "IDISP017:Prefer using", 
    Justification = "Reason...")]
```
<!-- end generated config severity -->