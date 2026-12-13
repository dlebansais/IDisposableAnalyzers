# Ownership transfer

By default, the analyzers assume that a method does not own the disposables passed to its parameters: the caller created them, so the caller disposes them. As a result:

* In the method, disposing a parameter, or a member assigned from a parameter, is reported by [IDISP007](IDISP007.md).
* In the caller, a disposable passed to the method still has to be disposed, or [IDISP001](IDISP001.md) and [IDISP004](IDISP004.md) report it.

Some constructors and methods acquire ownership of what they are given instead: they dispose it themselves, usually when the object that received it is disposed. This page explains how the analyzers learn about them.

A method that returns a disposable, directly or through an `out` parameter, always transfers ownership to its caller: an object that keeps a reference to the instance it returns should expose it as a property instead. Ownership transfer is therefore only declared for what a method or an object receives.

## Built-in conventions

.NET decides who disposes with a `bool` parameter in several constructors and methods. The analyzers read its value, a constant such as `true`, `false` or a `const` field, or the default value of the parameter, and know that the constructor or method acquires ownership of its disposable argument:

| Parameter | Acquires ownership when | Examples
| :-- | :-- | :--
| `leaveOpen`, `leaveInnerStreamOpen` | `false` | `StreamReader`, `GZipStream`, `ZipArchive`, `TarReader`, `SslStream`, `Encoding.CreateTranscodingStream`, `MemoryMappedFile.CreateFromFile`
| `disposeHandler` | `true` | `HttpClient`, `HttpMessageInvoker`
| `ownsSocket` | `true` | `NetworkStream`
| `ownsWebSocket` | `true` | `WebSocketStream.Create`
| `ownsStream` | `true` | `XmlDictionaryWriter.CreateTextWriter`, `JsonReaderWriterFactory.CreateJsonWriter`, `IXmlTextWriterInitializer.SetOutput`
| `closeAfterWrite` | `true` | `ResourceWriter.AddResource`

The `LeaveOpen` flag of the `PEStreamOptions` of `PEReader`, and of the `MetadataStreamOptions` of `MetadataReaderProvider.FromPortablePdbStream` and `MetadataReaderProvider.FromMetadataStream`, is read the same way: without it, the reader owns its stream. It also applies to a method declared in source that has such a parameter, but only when the argument is a constant: otherwise the analyzers look at what the method does with its stream.

When the argument is not a constant, such as a variable or a `static readonly` field, the analyzers cannot know its value, and assume that the caller keeps ownership.

The parameter is recognized by its name, in any constructor or method, so a type of your own or of a library that follows the same convention is handled the same way. It applies to the arguments of the call, and to the receiver of an extension method such as `stream.Wrap(leaveOpen: true)`.

The analyzers also know the .NET constructors and methods without such a parameter that acquire ownership: the types that wrap a stream or a handler, such as `StreamReader`, `GZipStream`, `TarWriter`, `ResourceWriter`, `XmlTextReader` or `HttpClient`; the readers and writers created by `XmlDictionaryReader`, `XmlDictionaryWriter` and `JsonReaderWriterFactory`, which own their stream; and `WebSocketStream.Create` with a close timeout, which owns its WebSocket. `CryptoStream` owns its stream, but never its `ICryptoTransform`, whatever the value of `leaveOpen`.

## The AcquireOwnership attribute

In code you write, mark what acquires ownership with the `[IDisposableAnalyzers.AcquireOwnership]` attribute. It means: whoever receives the disposable through this parameter or property acquires ownership of it.

```csharp
using IDisposableAnalyzers;

public sealed class Reader : IDisposable
{
    private readonly Stream stream;
    private Stream? log;

    public Reader([AcquireOwnership] Stream stream)
    {
        this.stream = stream;
    }

    [AcquireOwnership]
    public Stream? Log
    {
        get => this.log;
        set
        {
            this.log?.Dispose();
            this.log = value;
        }
    }

    public void Dispose()
    {
        this.stream.Dispose();
        this.log?.Dispose();
    }
}
```

| Target | Who acquires ownership
| :-- | :--
| A parameter of a constructor or method | The constructor or method: it disposes the argument, now or later.
| A positional parameter of a record, `record R([AcquireOwnership] A A)` | The constructor, and the property that the parameter initializes: the one the compiler declares, or one declared as `public A A { get; init; } = A;`. With `[property: AcquireOwnership]`, only the property.
| The `this` parameter of an extension method | The extension method, as for any other parameter, whether it is called with `.` or `?.`.
| The receiver parameter of an extension block, `extension([AcquireOwnership] Foo.A a)` | Every method of the block, whether it is called on the receiver or as a static method.
| A parameter of an indexer | The instance: it disposes the argument, now or later.
| A property | The instance: assigning the property hands the value over. It is the counterpart of a constructor parameter for a disposable that can be replaced.

With the attribute:

* In the caller, the disposable passed to the parameter or assigned to the property no longer needs to be disposed. When it is passed to a constructor, it is disposed with the new instance, and IDISP001 and IDISP004 apply to that instance instead. When the type of the new instance is not disposable, the constructor acquires ownership like a method, and there is nothing else to dispose in the caller.
* In the method or type that acquires ownership, the value is handled like a value it created: disposing it is not reported by IDISP007, and the rules for created values apply. A member assigned from it must be disposed ([IDISP002](IDISP002.md)), by a disposable type ([IDISP006](IDISP006.md)), and a setter or method that replaces it must dispose the previous value first ([IDISP003](IDISP003.md)). The same is true of a method that assigns another value to the parameter itself. A method that disposes the parameter must not use it afterwards ([IDISP016](IDISP016.md)). A setter that acquires ownership disposes the value it replaces, so the caller that assigns the property again does not have to.

A parameter of a primary constructor that the members of the type use, `class Reader([AcquireOwnership] Stream stream)`, and the property that the compiler declares for a positional parameter of a record are checked like a field assigned from the parameter: IDISP002 or IDISP006 is reported on the parameter. A parameter that is only used in the initializers of the fields and properties, or given to the constructor of the base type, is not: the member or the base type owns its value.

An auto-property with the attribute, or a property that uses the `field` keyword, is checked like a property with a declared backing field: the property itself is reported by IDISP002 or IDISP006. The setter of an auto-property cannot dispose the value it replaces, and replacing it from outside the type is not reported: use an auto-property for a value that is assigned once, for example with an `init` accessor, and write the setter otherwise.

On an `out` or a `ref` parameter the attribute is ignored and reported by [IDISP027](IDISP027.md): the value of an `out` parameter goes to the caller, and a `ref` parameter passes its value both ways.

### Where the attribute comes from

The package adds the source of the attribute to every project that references it, as an `internal` class: there is no assembly to reference and no dependency for the users of your library. The attribute is kept in the compiled assembly, so the analyzers see it in every project that uses your library.

A library that wants to declare ownership transfers for its users, without being analyzed itself, sets `IDisposableAnalyzersAnalysis` to `false`:

```xml
<PropertyGroup>
  <IDisposableAnalyzersAnalysis>false</IDisposableAnalyzersAnalysis>
</PropertyGroup>

<ItemGroup>
  <PackageReference Include="dlebansais.IDisposableAnalyzers" Version="5.0.0" PrivateAssets="all" />
</ItemGroup>
```

`ExcludeAssets="analyzers"` on the package reference does not work for this: the .NET SDK loads the analyzers of a package even when they are excluded.

Setting `IDisposableAnalyzersAttributes` to `false` removes the source of the attribute from the project. This is needed when a project sees the attribute of another project through `InternalsVisibleTo`, which the compiler reports as warning CS0436. The source is also left out automatically when the project references the `IDisposableAnalyzers.Attributes` assembly of the 4.x versions, whose attribute has the same name and keeps working.

## Interfaces, virtual members and overrides

A transfer declared on a member of an interface, or on a `virtual` or `abstract` member, is a contract: it also applies to the members that implement or override it, which do not have to repeat it.

```csharp
public interface IHolder
{
    void Take([AcquireOwnership] Stream stream);
}

public sealed class Holder : IHolder, IDisposable
{
    private Stream? stream;

    public void Take(Stream stream) // Acquires ownership too.
    {
        this.stream?.Dispose();
        this.stream = stream;
    }

    public void Dispose() => this.stream?.Dispose();
}
```

* It applies to every level of overrides, to implicit and explicit implementations, to the members of the interfaces that an interface inherits, and to the members of generic interfaces and base types.
* It applies to the parameters of methods and indexers, and to properties: the attribute on a property of an interface applies to the setter of the property that implements it.
* In the caller, it applies when the member is called on the concrete type as well as on the interface or the base type. In the implementation or the override, the value is handled like a value it created.
* An implementation or an override cannot opt out: a caller that only knows the interface or the base type relies on the contract.
* The opposite does not apply. A transfer declared on an implementation or an override has no effect on the calls through the interface or the base type: declare it there instead.
* It does not apply to a member that a class inherits from a base type that does not declare the interface itself: in `class Derived : Base, IHolder`, the method `Base.Take` implements `IHolder.Take`, but `Base` may be used without `Derived`. The contract applies to the calls through the interface only. Repeat the transfer on the method of the base type, or name that method in the configuration file.

The same is true of an entry of the configuration file that names the member of the interface or of the base type.

## Configuration file

For constructors, methods and properties whose source you cannot change, typically in a library, a configuration file declares which parameters acquire ownership. The declaration applies to every call of the constructor or method in the project, and to the members that [implement or override](#interfaces-virtual-members-and-overrides) it.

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
| `parameter` | The index of the parameter that acquires ownership, `0` for the first one. When it is missing, the first parameter is used.
| `symbol`    | The constructor or method, with the namespace of every type: `Foo.B.B(Foo.A)` for a constructor of `Foo.B` that takes a `Foo.A`, `Foo.B.Init(Foo.A, int)` for a method, `Foo.B.this[Foo.A]` for an indexer, `Foo.B.Content.set` for the setter of the `Content` property.
| `type`      | The name of the type that declares the constructor or method, without namespace.
| `namespace` | The namespace of that type.
| `assembly`  | The name of the assembly that contains the type, without the `.dll` extension. The start of the name is enough.

An entry has the same effect as the attribute on the parameter, or on the property for a setter. Like the attribute, an entry on an `out` or a `ref` parameter is ignored and reported.

### Writing `symbol`

`symbol` is the constructor or method as the compiler displays it, for example in the tooltip of Visual Studio:

* Types are written with their namespace, except the types that have a C# keyword: `string`, `int`, `object`.
* Spaces after commas are optional.
* A reference type can be written without the `?` of a nullable annotation: `Foo.B.B(Foo.A)` also matches `B(A? a)`. A nullable value type keeps its `?`: `int?` and `int` are different parameters.
* For a member of a generic type or a generic method, write the declaration, not a use: `Foo.G<T>.G(Foo.A, T)`.
* An extension method can be written as declared, with its receiver as the first parameter (`Foo.Ext.Init(Foo.D, Foo.A)`, `"parameter": 1`), or as called on the receiver (`Foo.D.Init(Foo.A)`, `"parameter": 0`). In both cases `type` is the static class that declares the method: `Ext`.
* A method of an extension block, `extension(Foo.D d) { public void Init(Foo.A a) { } }` in `Ext`, is written like the extension method it replaces: `Foo.Ext.Init(Foo.D, Foo.A)` with `"parameter": 1`, or `Foo.D.Init(Foo.A)` with `"parameter": 0`. With `"parameter": 0`, the first form names the receiver, for this method only. The type parameters of the block come before those of the method: `Foo.Ext.Init<T, U>(Foo.G<T>, Foo.A, U)`. A static method has no receiver parameter, `Foo.Ext.Create(Foo.A)`, and a setter is written as the static method that implements it, `Foo.Ext.set_Content(Foo.D, Foo.A)` with `"parameter": 1`.
* An indexer is written `Foo.B.this[Foo.A]`, without `get` or `set`: the entry applies to both accessors.
* The setter of a property is written `Foo.B.Content.set`, with `"parameter": 0` for its value. This form also names an `init` accessor, which can be written `Foo.B.Content.init` too.

### Checking the configuration

Problems in the file are reported as [IDISP027](IDISP027.md) warnings, in the file itself:

* The file is not valid JSON. Comments and trailing commas are accepted. Objects and arrays can be nested at most 64 levels deep.
* An entry is not an object, has no `symbol`, `type`, `namespace` or `assembly`, or has a value of the wrong type. Such an entry is ignored; the valid entries still apply.
* An entry names an `out` or a `ref` parameter. As for the attribute, the entry is ignored.
* An entry matches a constructor or method in another assembly than `assembly`. The entry is applied anyway, unless it names an `out` or a `ref` parameter, so that a file that worked with the first version of this feature, where `assembly` was not checked, keeps working; fix `assembly` to remove the warning.

An entry that matches nothing is not reported, because the same file may be shared by several projects that do not all use the same libraries.

Only the first file named `IDisposableAnalyzers.json` (in any case and in any folder) among the additional files of a project is read.

## Compatibility with the first version

Code and files written for the first version of this feature, in the 4.x versions of [dlebansais.IDisposableAnalyzers](https://www.nuget.org/packages/dlebansais.IDisposableAnalyzers/), keep working without change:

* The attribute of the `dlebansais.IDisposableAnalyzers.Attributes` package is recognized. That package is no longer needed and can be removed.
* Every entry of the configuration file that matched before still matches. `namespace` keeps its tolerant comparison: the configured value only has to end with the last segment of the real namespace.
* The `debug_file_path` setting is accepted and ignored: analyzers must not write files, and the problems it helped to find are now reported as IDISP027 warnings.

One thing is new: a method or type that acquires ownership is now checked like one that created the value, so it can get IDISP002, IDISP003 or IDISP006 warnings it did not get before, when it does not dispose what it acquired, or IDISP016 when it uses a parameter after disposing it.
