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
* **Tests.** The tests run on NUnit 5 and Microsoft.Testing.Platform, with the classic NUnit assertions replaced by `Assert.That`. This revealed tests that had never run: a test missing its `[Test]` attribute, and 16 tests in a generic fixture that NUnit 4 did not discover. They now run and pass.
* **Dependencies.** The packages are on their latest versions, and the vulnerable ones are gone. Entity Framework Core is held back on purpose on version 10, the last for .NET 10. The build is free of warnings.
* **Visual Studio extension.** The VSIX installs in Visual Studio 2026, on x64 and Arm64.
* **New C# features.** Support for the features of C# 11 to 14 is in progress. A `Dispose`, `Dispose(bool)` or `DisposeAsync` method declared in a C# 14 extension block is no longer treated as the dispose method of a type, so IDISP009 and IDISP023 no longer report it. A type with a primary constructor, or a positional record, that disposes a parameter in its `Dispose` method, directly or through a member initialized from it, now owns the argument passed to it, so IDISP001 and IDISP004 no longer report that argument. A type that only reads the parameter is still reported. The body of a C# 14 partial constructor, or of a partial method or property, is now read from its implementing declaration, so a partial constructor that takes ownership of an argument is recognized too. IDISP002 now also finds a field or property assigned in a constructor declared in another part of a partial type. A property whose accessors use the C# 14 `field` keyword, such as a lazy `get => field ??= new()`, is now analyzed like an auto-property: IDISP002, IDISP006 and IDISP008 report it, and the code fixes handle it. IDISP003 now recognizes `field?.Dispose()` in a setter, and reports a value assigned to `field` when the property initializer already created one. A C# 12 collection expression is now handled like an array or collection initializer: a local placed in a collection expression, as an element or next to a spread, is no longer reported by IDISP001 when the collection is stored in a field or is a `CompositeDisposable`, and a created element of a discarded collection expression is reported by IDISP004. A collection expression of a disposable type, including a `[CollectionBuilder]` type, is a creation that IDISP001 and IDISP002 report, with their code fixes. A C# 13 type parameter that `allows ref struct` is now disposable when one of its constraints is, so IDISP001 and IDISP004 report a `new T()` that is not disposed. A member of a C# 14 extension block that returns its receiver, such as the `DisposeWith` of ReactiveUI 28, is now recognized in source and in compiled assemblies, and in its static form `DisposableExtensions.DisposeWith(x, c)`, so IDISP004 no longer reports the value passed to it. IDISP001 no longer reports a local passed later to any `DisposeWith`, such as `stream.DisposeWith(c);`, whether it is the System.Reactive one, the ReactiveUI one or one declared in source, called as an extension or in its static form. With this support, the tests and sample projects now use ReactiveUI 28 and check its `DisposeWith`, declared in an extension block. ReactiveUI 28 removed the `DisposableMixins.DisposeWith` of older versions, still recognized by the analyzers, so a compiled stand-in keeps its tests. A user-defined operator now receives its operand like a method receives an argument, for a C# 14 instance compound assignment operator such as `void operator +=(Stream stream)` and for static operators such as `+`: IDISP001 no longer reports a local passed to an operator that stores it, IDISP004 reports a created value passed to an operator that does not, and IDISP007 no longer reports a field changed in place by an instance `+=` operator. A call to the `Dispose` method of a ref struct that does not implement `IDisposable`, such as the `Lock.Scope` returned by `System.Threading.Lock.EnterScope()`, is now recognized as a dispose call: IDISP017 suggests a `using` for it, IDISP016 reports a use after it, and IDISP001 no longer reports a local disposed this way. A `lock` statement on a `Lock` stays silent. IDISP004 now checks the arguments passed to a base constructor, through `base(...)`, `this(...)` or the base type of a primary constructor: a created value is reported when the constructor does not take ownership of it, and not when the type or a derived type disposes it. IDISP012 now also reports an expression-bodied indexer, including a C# 14 partial indexer, that returns a created value. The probes also found older gaps, now fixed: IDISP001 reports a local assigned from a method declared in source that returns its created receiver, such as `var s = new MemoryStream().Fluent();`, and IDISP004 still reports only the created receiver. IDISP001 and IDISP004 no longer report a value passed to `ImmutableArray.Create` or a similar factory whose result is stored, a value passed to a wrapper that copies its collection parameter with `ToArray()`, `ToList()` or `[.. items]` before storing and disposing it, or a value placed in an array or collection expression passed to such a wrapper held in a `using` local. A type that implements only `IAsyncDisposable` is now disposable in every rule, so IDISP001, IDISP002, IDISP003, IDISP004, IDISP005, IDISP006, IDISP008 and IDISP011 report it like an `IDisposable`, and `await using` or `DisposeAsync` disposes it. The using code fix writes `await using` for it in an async function and is not offered elsewhere, and the fixes that would write a synchronous `Dispose` are not offered. IDISP006 now says `Implement IAsyncDisposable` for such a member and no longer reports a type that has a `DisposeAsync` method. In a type that implements both interfaces, such a member only needs to be disposed in `DisposeAsync`. The `CancellationTokenRegistration` returned by `CancellationToken.Register` is now a created value, so IDISP001, IDISP002, IDISP004 and IDISP006 report a registration that is not disposed, except on `CancellationToken.None`, on `default(CancellationToken)`, or on the `Token` of a local `CancellationTokenSource` disposed in the same method and not returned or stored, the common idiom that stays silent. The dispose member fix no longer writes `?.Dispose()` for a field of a value type.

Next steps: support for the C# features added since the original project stopped, then new features.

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
