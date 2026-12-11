# Ownership transfer

By default, the analyzers assume that a method does not own the disposables passed to its parameters: the caller created them, so the caller disposes them. As a result:

* In the method, disposing a parameter, or a member assigned from a parameter, is reported by [IDISP007](IDISP007.md).
* In the caller, a disposable passed to the method still has to be disposed, or [IDISP001](IDISP001.md) and [IDISP004](IDISP004.md) report it.

Some constructors and methods take ownership of what they are given instead: they dispose it themselves, usually when the object that received it is disposed. This page explains how the analyzers learn about them.

## Built-in conventions

A constructor with a `leaveOpen` or a `disposeHandler` parameter takes ownership of its disposable argument when `leaveOpen` is `false` or `disposeHandler` is `true`, respectively. See this [StreamReader constructor](https://learn.microsoft.com/en-us/dotnet/api/system.io.streamreader.-ctor#system-io-streamreader-ctor(system-io-stream-system-text-encoding-system-boolean-system-int32-system-boolean)) and this [HttpClient constructor](https://learn.microsoft.com/en-us/dotnet/api/system.net.http.httpclient.-ctor#system-net-http-httpclient-ctor(system-net-http-httpmessagehandler-system-boolean)) for examples. When you write such a type, following this convention is enough.

The analyzers also know the types of .NET that take ownership of a stream or a handler, such as `StreamReader`, `GZipStream` or `HttpClient`.

## Configuration file

For other constructors and methods, typically in a library whose source you cannot change, a configuration file declares which parameters take ownership. The declaration applies to every call of the constructor or method in the project.

Create a file called `IDisposableAnalyzers.json`, for example next to the project file:

```json
{
  "ownership_transfer_options": [
    {
      "parameter": 0,
      "symbol": "Foo.B.B(Foo.A)",
      "type": "B",
      "namespace": "Foo",
      "assembly": "Foo"
    }
  ]
}
```

Then add it to the project as an additional file, so that the analyzers can read it:

```xml
<ItemGroup>
  <AdditionalFiles Include="IDisposableAnalyzers.json" />
</ItemGroup>
```

Each entry of `ownership_transfer_options` describes one parameter:

| Property    | Value
| :--         | :--
| `parameter` | The index of the parameter that takes ownership, `0` for the first one. When it is missing, the first parameter is used.
| `symbol`    | The constructor or method, with the namespace of every type: `Foo.B.B(Foo.A)` for a constructor of `Foo.B` that takes a `Foo.A`, `Foo.B.Init(Foo.A, int)` for a method.
| `type`      | The name of the type that declares the constructor or method, without namespace.
| `namespace` | The namespace of that type.
| `assembly`  | The name of the assembly that contains the type, without the `.dll` extension. The start of the name is enough.

With this entry:

* In the caller, `new B(a)` takes ownership of `a`, which no longer needs to be disposed: it is disposed with the new `B` instance, and IDISP001 and IDISP004 apply to that instance instead.
* In the constructor, when its source is in the project, the parameter is no longer injected: `B` may dispose it without IDISP007.

### Writing `symbol`

`symbol` is the constructor or method as the compiler displays it, for example in the tooltip of Visual Studio:

* Types are written with their namespace, except the types that have a C# keyword: `string`, `int`, `object`.
* Spaces after commas are optional.
* A reference type can be written without the `?` of a nullable annotation: `Foo.B.B(Foo.A)` also matches `B(A? a)`. A nullable value type keeps its `?`: `int?` and `int` are different parameters.
* For a member of a generic type or a generic method, write the declaration, not a use: `Foo.G<T>.G(Foo.A, T)`.
* An extension method can be written as declared, with its receiver as the first parameter (`Foo.Ext.Init(Foo.D, Foo.A)`, `"parameter": 1`), or as called on the receiver (`Foo.D.Init(Foo.A)`, `"parameter": 0`). In both cases `type` is the static class that declares the method: `Ext`.

### Checking the configuration

Problems in the file are reported as [IDISP027](IDISP027.md) warnings, in the file itself:

* The file is not valid JSON. Comments and trailing commas are accepted.
* An entry is not an object, has no `symbol`, `type`, `namespace` or `assembly`, or has a value of the wrong type. Such an entry is ignored; the valid entries still apply.
* An entry matches a constructor or method in another assembly than `assembly`. The entry is applied anyway, so that a file that worked with the first version of this feature, where `assembly` was not checked, keeps working; fix `assembly` to remove the warning.

An entry that matches nothing is not reported, because the same file may be shared by several projects that do not all use the same libraries.

Only the first file named `IDisposableAnalyzers.json` (in any case and in any folder) among the additional files of a project is read.

### Compatibility with the first version

Files written for the first version of this feature, in the 4.x versions of [dlebansais.IDisposableAnalyzers](https://www.nuget.org/packages/dlebansais.IDisposableAnalyzers/), keep working without change:

* Every entry that matched before still matches. `namespace` keeps its tolerant comparison: the configured value only has to end with the last segment of the real namespace.
* The `debug_file_path` setting is accepted and ignored: analyzers must not write files, and the problems it helped to find are now reported as IDISP027 warnings.
