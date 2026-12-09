# IDisposableAnalyzers
Roslyn analyzers for IDisposable

## About this fork

This repository is a fork of [DotNetAnalyzers/IDisposableAnalyzers](https://github.com/DotNetAnalyzers/IDisposableAnalyzers), created by Johan Larsson. The original project has not been updated since June 2024 and does not support recent versions of C#, Roslyn and .NET. This fork brings it up to date, starting from the last upstream commit. The rest of this README is the original documentation, and will be updated when the work is complete.

Work done so far:

* **Gu.Roslyn.Extensions.** The analyzers depend on [Gu.Roslyn.Extensions](https://github.com/GuOrg/Gu.Roslyn.Extensions), also by Johan Larsson (MIT license), which is no longer maintained either. Its source (version 0.17.1) is now part of this repository, with the unused files removed.
* **Toolchain.** The tests and sample projects target .NET 10 and Roslyn 5. The analyzers reference Roslyn 5.0, so they run in Visual Studio 2026 and with the .NET 10 SDK. The code fixes moved to their own assembly, and the NuGet package is built by a dedicated project.
* **Fixes from other forks.** Five fixes come from [IDisposableAnalyzers.Reloaded](https://github.com/GioAbq/IDisposableAnalyzers.Reloaded) by Jan Abramek, with their tests:
  * IDISP004 no longer reports an enumerable created in a `foreach` expression. This fix includes upstream pull request [#574](https://github.com/DotNetAnalyzers/IDisposableAnalyzers/pull/574) by [Corniel](https://github.com/Corniel).
  * The analyzers no longer crash on function pointer calls or on multi-targeted compilations.
  * IDISP003 no longer reports a `using var` captured before a reassignment.
  * IDISP013 no longer reports an awaitable inside a lambda.
  * IDISP004 no longer reports `TcpClient.GetStream`.

  A test for `DisposeWith` in System.Reactive 6.1 also comes from that fork.

  The support for types that implement only `IAsyncDisposable` starts from a fix by [Bouke Haarsma](https://github.com/Bouke) in [his fork](https://github.com/Bouke/IDisposableAnalyzers/tree/async-disposable), with its tests.

  The handling of `CancellationToken.Register` answers an issue raised by [ycherkes](https://github.com/ycherkes) in [his fork](https://github.com/ycherkes/IDisposableAnalyzers/tree/ycherkes/fix-cancellation-token-registration), which made every registration a creation.
* **Bug fixes.** A systematic review of the analyzers found 43 problems, each now covered by regression tests: one code fix crash, 19 false positives, 14 missing diagnostics, 6 code fixes that produced wrong code, and 3 follow-ups. Two of them turned out to be already fixed and only gained tests.
* **Tests.** The tests run on NUnit 5 and Microsoft.Testing.Platform, with the classic NUnit assertions replaced by `Assert.That`. This revealed tests that had never run: a test missing its `[Test]` attribute, and 16 tests in a generic fixture that NUnit 4 did not discover. They now run and pass. A `DisposeWith` test ignored since 2020 now passes too.
* **Dependencies.** The packages are on their latest versions, and the vulnerable ones are gone. Entity Framework Core is held back on purpose on version 10, the last for .NET 10. The build is free of warnings.
* **Documentation.** The pages of IDISP009, IDISP010, IDISP012, IDISP024 and IDISP025 were empty templates. They now explain each rule, with examples.
* **Visual Studio extension.** The VSIX installs in Visual Studio 2026, on x64 and Arm64.
* **New C# features.** The analyzers now understand the features of C# 11 to 14:
  * **Primary constructors and positional records.** A type that disposes a constructor parameter, directly or through a member initialized from it, owns the argument passed to it, so IDISP001 and IDISP004 no longer report that argument. A type that only reads the parameter is still reported.
  * **Partial members.** The body of a partial constructor, method or property is read from its implementing declaration. IDISP002 also finds a member assigned in a constructor declared in another part of a partial type.
  * **The `field` keyword.** A property whose accessors use `field`, such as a lazy `get => field ??= new()`, is analyzed like an auto-property by IDISP002, IDISP003, IDISP006 and IDISP008, and by their code fixes.
  * **Collection expressions.** They are handled like array and collection initializers: a local stored through a collection expression is not reported, a created element of a discarded one is, and a collection expression of a disposable type, including a `[CollectionBuilder]` type, is a creation.
  * **Extension blocks.** A `Dispose`, `Dispose(bool)` or `DisposeAsync` declared in an extension block is not the dispose method of a type (IDISP009, IDISP023). A member that returns its receiver, such as the `DisposeWith` of ReactiveUI 28, is recognized in source and in compiled assemblies, also in its static form. The tests and samples now use ReactiveUI 28, and a compiled stand-in keeps the tests of the `DisposableMixins.DisposeWith` of older versions, which the analyzers still recognize. Its `DisposeWith()` and `DisposeWith(Action)` overloads, which return a new disposable that owns the receiver, are recognized as such: the receiver is owned by the returned wrapper, and IDISP001 reports the wrapper when it is not disposed.
  * **User-defined operators.** An operator receives its operand like a method receives an argument, for C# 14 instance compound assignment operators such as `void operator +=(Stream stream)` and for static operators (IDISP001, IDISP004, IDISP007). An operator or an explicit conversion that wraps its operand, such as `=> new Wrapper(stream)`, takes ownership of it like a constructor: IDISP001 reports the result and not the operand, and IDISP004 reports both the ignored result and the created operand it owns. The C# 14 instance `++` and `--` operators already work without changes, and tests cover them.
  * **Ref structs.** A type parameter that `allows ref struct` is disposable when one of its constraints is. The pattern `Dispose` of a ref struct, such as the `Lock.Scope` returned by `Lock.EnterScope()`, is a dispose call for IDISP001, IDISP016 and IDISP017. A `lock` statement on a `Lock` stays silent.
* **Design changes.**
  * A type that implements only `IAsyncDisposable` is now disposable in every rule, disposed by `await using` or `DisposeAsync`. The using code fix writes `await using` in an async function and is not offered elsewhere. IDISP006 asks to implement `IAsyncDisposable` for such a member, and in a type that implements both interfaces, the member only needs to be disposed in `DisposeAsync`.
  * The `CancellationTokenRegistration` returned by `CancellationToken.Register` or `UnsafeRegister` is now a created value (IDISP001, IDISP002, IDISP004, IDISP006), except on `CancellationToken.None`, on `default`, or on the `Token` of a local `CancellationTokenSource` disposed in the same method, directly or through a local copy of the token, the common idiom that stays silent.
* **More bug fixes.** Testing the new features revealed older gaps, now fixed:
  * IDISP004 checks the arguments passed to a base constructor, through `base(...)`, `this(...)` or the base type of a primary constructor.
  * IDISP012 reports an expression-bodied indexer that returns a created value.
  * IDISP004 reports a created value passed to a method that only returns it, such as `E.Fluent(File.OpenRead(path));`, when the result is ignored. This also covers the static form of an extension method.
  * A method, operator or conversion that returns a target-typed `new(...)`, such as `=> new(stream)`, now creates a value, like one that returns `new Wrapper(stream)`. IDISP004 also reports a created value passed to a method that wraps it in its return value, when the result is ignored.
  * IDISP001 reports a local assigned from a method declared in source that returns its created receiver, such as `var s = new MemoryStream().Fluent();`.
  * IDISP001 no longer reports a local passed later to any `DisposeWith`, or a value passed to `ImmutableArray.Create`, to a wrapper that copies its collection parameter before storing it, or to such a wrapper held in a `using` local.
  * The dispose member fix no longer writes `?.Dispose()` for a field of a value type. It also writes `this.x.Dispose()` rather than `this.x?.Dispose()` for a member that cannot be null when nullable reference types are enabled in the project: it saw them only when enabled by a `#nullable` directive.
* **New features.**
  * IDISP017 now suggests `await using` for an awaited `DisposeAsync()` call, under the same conditions as for `Dispose()`. With `ConfigureAwait`, the code fix keeps it by writing `await using (stream.ConfigureAwait(false))`, and adds `using System.Threading.Tasks;` when needed. Upstream issue [#204](https://github.com/DotNetAnalyzers/IDisposableAnalyzers/issues/204) had silenced the rule for this code, when only a plain `using` could be suggested.
  * The fixes of IDISP002 and IDISP003 in a test class now dispose a member that implements only `IAsyncDisposable` in its cleanup method, with `await`. A `void` cleanup method becomes `async Task` when nothing depends on its signature, and a missing `TearDown` is created as `async Task`.
  * A field or property declared as `object` that holds only values implementing just `IAsyncDisposable` is now handled as async-only: IDISP006 asks for `IAsyncDisposable`, IDISP002 expects it in `DisposeAsync` only, and the fixes await `DisposeAsync` through a cast instead of writing a `Dispose` call that would do nothing.

Next steps: new features.

[![License](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)
[![Gitter](https://badges.gitter.im/DotNetAnalyzers/IDisposableAnalyzers.svg)](https://gitter.im/DotNetAnalyzers/IDisposableAnalyzers?utm_source=badge&utm_medium=badge&utm_campaign=pr-badge&utm_content=badge)
[![Build status](https://ci.appveyor.com/api/projects/status/nt35pbd1r08vj2m8/branch/master?svg=true)](https://ci.appveyor.com/project/JohanLarsson/idisposableanalyzers/branch/master)
[![Build Status](https://dev.azure.com/DotNetAnalyzers/IDisposableAnalyzers/_apis/build/status/IDisposableAnalyzers-CI?branchName=master)](https://dev.azure.com/DotNetAnalyzers/IDisposableAnalyzers/_build/latest?definitionId=1&branchName=master)
[![NuGet](https://img.shields.io/nuget/v/IDisposableAnalyzers.svg)](https://www.nuget.org/packages/IDisposableAnalyzers/)

![animation](https://user-images.githubusercontent.com/1640096/51797806-5efa7380-220a-11e9-918d-c1b39da79c38.gif)

* 3.x versions are for Visual Studio 2019.
* 2.x versions are for Visual Studio 2017.
* 1.x versions are for Visual Studio 2015.

| Id       | Title
| :--      | :--
| [IDISP001](https://github.com/DotNetAnalyzers/IDisposableAnalyzers/blob/master/documentation/IDISP001.md)| Dispose created
| [IDISP002](https://github.com/DotNetAnalyzers/IDisposableAnalyzers/blob/master/documentation/IDISP002.md)| Dispose member
| [IDISP003](https://github.com/DotNetAnalyzers/IDisposableAnalyzers/blob/master/documentation/IDISP003.md)| Dispose previous before re-assigning
| [IDISP004](https://github.com/DotNetAnalyzers/IDisposableAnalyzers/blob/master/documentation/IDISP004.md)| Don't ignore created IDisposable
| [IDISP005](https://github.com/DotNetAnalyzers/IDisposableAnalyzers/blob/master/documentation/IDISP005.md)| Return type should indicate that the value should be disposed
| [IDISP006](https://github.com/DotNetAnalyzers/IDisposableAnalyzers/blob/master/documentation/IDISP006.md)| Implement IDisposable
| [IDISP007](https://github.com/DotNetAnalyzers/IDisposableAnalyzers/blob/master/documentation/IDISP007.md)| Don't dispose injected
| [IDISP008](https://github.com/DotNetAnalyzers/IDisposableAnalyzers/blob/master/documentation/IDISP008.md)| Don't assign member with injected and created disposables
| [IDISP009](https://github.com/DotNetAnalyzers/IDisposableAnalyzers/blob/master/documentation/IDISP009.md)| Add IDisposable interface
| [IDISP010](https://github.com/DotNetAnalyzers/IDisposableAnalyzers/blob/master/documentation/IDISP010.md)| Call base.Dispose(disposing)
| [IDISP011](https://github.com/DotNetAnalyzers/IDisposableAnalyzers/blob/master/documentation/IDISP011.md)| Don't return disposed instance
| [IDISP012](https://github.com/DotNetAnalyzers/IDisposableAnalyzers/blob/master/documentation/IDISP012.md)| Property should not return created disposable
| [IDISP013](https://github.com/DotNetAnalyzers/IDisposableAnalyzers/blob/master/documentation/IDISP013.md)| Await in using
| [IDISP014](https://github.com/DotNetAnalyzers/IDisposableAnalyzers/blob/master/documentation/IDISP014.md)| Use a single instance of HttpClient
| [IDISP015](https://github.com/DotNetAnalyzers/IDisposableAnalyzers/blob/master/documentation/IDISP015.md)| Member should not return created and cached instance
| [IDISP016](https://github.com/DotNetAnalyzers/IDisposableAnalyzers/blob/master/documentation/IDISP016.md)| Don't use disposed instance
| [IDISP017](https://github.com/DotNetAnalyzers/IDisposableAnalyzers/blob/master/documentation/IDISP017.md)| Prefer using
| [IDISP018](https://github.com/DotNetAnalyzers/IDisposableAnalyzers/blob/master/documentation/IDISP018.md)| Call SuppressFinalize
| [IDISP019](https://github.com/DotNetAnalyzers/IDisposableAnalyzers/blob/master/documentation/IDISP019.md)| Call SuppressFinalize
| [IDISP020](https://github.com/DotNetAnalyzers/IDisposableAnalyzers/blob/master/documentation/IDISP020.md)| Call SuppressFinalize(this)
| [IDISP021](https://github.com/DotNetAnalyzers/IDisposableAnalyzers/blob/master/documentation/IDISP021.md)| Call this.Dispose(true)
| [IDISP022](https://github.com/DotNetAnalyzers/IDisposableAnalyzers/blob/master/documentation/IDISP022.md)| Call this.Dispose(false)
| [IDISP023](https://github.com/DotNetAnalyzers/IDisposableAnalyzers/blob/master/documentation/IDISP023.md)| Don't use reference types in finalizer context
| [IDISP024](https://github.com/DotNetAnalyzers/IDisposableAnalyzers/blob/master/documentation/IDISP024.md)| Don't call GC.SuppressFinalize(this) when the type is sealed and has no finalizer
| [IDISP025](https://github.com/DotNetAnalyzers/IDisposableAnalyzers/blob/master/documentation/IDISP025.md)| Class with no virtual dispose method should be sealed
| [IDISP026](https://github.com/DotNetAnalyzers/IDisposableAnalyzers/blob/master/documentation/IDISP026.md)| Class with no virtual DisposeAsyncCore method should be sealed
| [SyntaxTreeCacheAnalyzer]()| Controls caching of for example semantic models for syntax trees

## Using IDisposableAnalyzers

The preferable way to use the analyzers is to add the nuget package [IDisposableAnalyzers](https://www.nuget.org/packages/IDisposableAnalyzers/)
to the project(s).

The severity of individual rules may be configured using [rule set files](https://msdn.microsoft.com/en-us/library/dd264996.aspx)
in Visual Studio 2015.

## Installation

IDisposableAnalyzers can be installed using:
- [Paket](https://fsprojects.github.io/Paket/) 
- NuGet command line
- NuGet Package Manager in Visual Studio.


**Install using the command line:**
```bash
paket add IDisposableAnalyzers --project <project>
```

or if you prefer NuGet
```bash
Install-Package IDisposableAnalyzers
```

## Updating

The ruleset editor does not handle changed IDs well, if things get out of sync you can try:

1) Close visual studio.
2) Edit the ProjectName.rulset file and remove the IDisposableAnalyzers element.
3) Start visual studio and add back the desired configuration.

Above is not ideal, sorry about this. Not sure if this is our bug.


## Current status

Early alpha, finds bugs in the code but there are also bugs in the analyzer. The analyzer will probably never be perfect as it is a pretty hard problem to solve but we can improve it one test case at the time.
Write issues for places where it should warn but does not or where it warns where there is no bug.
