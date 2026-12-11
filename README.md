# IDisposableAnalyzers

[![Build status](https://ci.appveyor.com/api/projects/status/ig9dbs6tya2fr9eo?svg=true)](https://ci.appveyor.com/project/dlebansais/idisposableanalyzers)
[![codecov](https://codecov.io/gh/dlebansais/IDisposableAnalyzers/graph/badge.svg?token=kRL0ekvJ0N)](https://codecov.io/gh/dlebansais/IDisposableAnalyzers)
[![CodeFactor](https://www.codefactor.io/repository/github/dlebansais/idisposableanalyzers/badge)](https://www.codefactor.io/repository/github/dlebansais/idisposableanalyzers)
[![NuGet](https://img.shields.io/nuget/v/dlebansais.IDisposableAnalyzers.svg)](https://www.nuget.org/packages/dlebansais.IDisposableAnalyzers)

Roslyn analyzers and code fixes for `IDisposable` and `IAsyncDisposable`: they report created values that are never disposed, members a type should dispose, disposables used after being disposed, and more.

+ This is a fork of [DotNetAnalyzers/IDisposableAnalyzers](https://github.com/DotNetAnalyzers/IDisposableAnalyzers), credits to Johan Larsson.
+ The analyzer includes bugs fixes imported from other forks, credits to [Bouke](https://github.com/Bouke/IDisposableAnalyzers), [Corniel](https://github.com/DotNetAnalyzers/IDisposableAnalyzers/pull/574), [GioAbq](https://github.com/GioAbq/IDisposableAnalyzers.Reloaded) and [ycherkes](https://github.com/ycherkes/IDisposableAnalyzers).
+ Over 120 bugs were fixed, credits to Claude Opus 5.5 (and myself for a few of them).
+ A new feature has been added: [ownership transfer](documentation/OwnershipTransfer.md).

## Installation

Add the package to each project to analyze:

```bash
dotnet add package dlebansais.IDisposableAnalyzers
```

or in the project file:

```xml
<PackageReference Include="dlebansais.IDisposableAnalyzers" Version="5.0.1" PrivateAssets="all" />
```

Remove the original `IDisposableAnalyzers` package if the project references it: both packages report the same rules, so every diagnostic would appear twice.

### Versions

* 5.x versions require Visual Studio 2026 or the .NET 10 SDK (Roslyn 5.0 or later).
* 4.x versions, from the original project and the first releases of this fork, are for Visual Studio 2022.
* 3.x versions are for Visual Studio 2019.
* 2.x versions are for Visual Studio 2017.
* 1.x versions are for Visual Studio 2015.

## Rules

| Id       | Title
| :--      | :--
| [IDISP001](https://github.com/dlebansais/IDisposableAnalyzers/blob/master/documentation/IDISP001.md)| Dispose created
| [IDISP002](https://github.com/dlebansais/IDisposableAnalyzers/blob/master/documentation/IDISP002.md)| Dispose member
| [IDISP003](https://github.com/dlebansais/IDisposableAnalyzers/blob/master/documentation/IDISP003.md)| Dispose previous before re-assigning
| [IDISP004](https://github.com/dlebansais/IDisposableAnalyzers/blob/master/documentation/IDISP004.md)| Don't ignore created IDisposable
| [IDISP005](https://github.com/dlebansais/IDisposableAnalyzers/blob/master/documentation/IDISP005.md)| Return type should indicate that the value should be disposed
| [IDISP006](https://github.com/dlebansais/IDisposableAnalyzers/blob/master/documentation/IDISP006.md)| Implement IDisposable
| [IDISP007](https://github.com/dlebansais/IDisposableAnalyzers/blob/master/documentation/IDISP007.md)| Don't dispose injected
| [IDISP008](https://github.com/dlebansais/IDisposableAnalyzers/blob/master/documentation/IDISP008.md)| Don't assign member with injected and created disposables
| [IDISP009](https://github.com/dlebansais/IDisposableAnalyzers/blob/master/documentation/IDISP009.md)| Add IDisposable interface
| [IDISP010](https://github.com/dlebansais/IDisposableAnalyzers/blob/master/documentation/IDISP010.md)| Call base.Dispose(disposing)
| [IDISP011](https://github.com/dlebansais/IDisposableAnalyzers/blob/master/documentation/IDISP011.md)| Don't return disposed instance
| [IDISP012](https://github.com/dlebansais/IDisposableAnalyzers/blob/master/documentation/IDISP012.md)| Property should not return created disposable
| [IDISP013](https://github.com/dlebansais/IDisposableAnalyzers/blob/master/documentation/IDISP013.md)| Await in using
| [IDISP014](https://github.com/dlebansais/IDisposableAnalyzers/blob/master/documentation/IDISP014.md)| Use a single instance of HttpClient
| [IDISP015](https://github.com/dlebansais/IDisposableAnalyzers/blob/master/documentation/IDISP015.md)| Member should not return created and cached instance
| [IDISP016](https://github.com/dlebansais/IDisposableAnalyzers/blob/master/documentation/IDISP016.md)| Don't use disposed instance
| [IDISP017](https://github.com/dlebansais/IDisposableAnalyzers/blob/master/documentation/IDISP017.md)| Prefer using
| [IDISP018](https://github.com/dlebansais/IDisposableAnalyzers/blob/master/documentation/IDISP018.md)| Call SuppressFinalize
| [IDISP019](https://github.com/dlebansais/IDisposableAnalyzers/blob/master/documentation/IDISP019.md)| Call SuppressFinalize
| [IDISP020](https://github.com/dlebansais/IDisposableAnalyzers/blob/master/documentation/IDISP020.md)| Call SuppressFinalize(this)
| [IDISP021](https://github.com/dlebansais/IDisposableAnalyzers/blob/master/documentation/IDISP021.md)| Call this.Dispose(true)
| [IDISP022](https://github.com/dlebansais/IDisposableAnalyzers/blob/master/documentation/IDISP022.md)| Call this.Dispose(false)
| [IDISP023](https://github.com/dlebansais/IDisposableAnalyzers/blob/master/documentation/IDISP023.md)| Don't use reference types in finalizer context
| [IDISP024](https://github.com/dlebansais/IDisposableAnalyzers/blob/master/documentation/IDISP024.md)| Don't call GC.SuppressFinalize(this) when the type is sealed and has no finalizer
| [IDISP025](https://github.com/dlebansais/IDisposableAnalyzers/blob/master/documentation/IDISP025.md)| Class with no virtual dispose method should be sealed
| [IDISP026](https://github.com/dlebansais/IDisposableAnalyzers/blob/master/documentation/IDISP026.md)| Class with no virtual DisposeAsyncCore method should be sealed
| [IDISP027](https://github.com/dlebansais/IDisposableAnalyzers/blob/master/documentation/IDISP027.md)| Fix the ownership transfer declaration
| [SyntaxTreeCacheAnalyzer](https://github.com/dlebansais/IDisposableAnalyzers/blob/master/documentation/SyntaxTreeCacheAnalyzer.md)| Controls caching of for example semantic models for syntax trees

## Configuration

The severity of each rule can be set in an `.editorconfig` file:

```ini
[*.cs]
dotnet_diagnostic.IDISP004.severity = none
dotnet_diagnostic.IDISP017.severity = suggestion
```

Each rule page also shows how to suppress a single occurrence with `#pragma warning disable` or `[SuppressMessage]`.

### Ownership transfer

By default, a method does not own the disposables passed to it: the caller must dispose them, and the method must not. The `[AcquireOwnership]` attribute, which the package adds to each project, marks the parameters and properties that acquire ownership of the value they receive. For code you cannot change, an `IDisposableAnalyzers.json` file added to the project declares the same. See [Ownership transfer](documentation/OwnershipTransfer.md).

## What this fork changes

The analyzers understand the features of C# 11 to 14: primary constructors, positional records, partial members, the `field` keyword, collection expressions, extension blocks, user-defined operators and ref structs. Tuples are handled as several variables, each created element followed separately. Types that implement only `IAsyncDisposable` are disposable in every rule, with code fixes that write `await using` and `await DisposeAsync()`. See the [release notes](RELEASE_NOTES.md) for the full list.

The fork also includes fixes from other forks of the original project:

* Five fixes from [IDisposableAnalyzers.Reloaded](https://github.com/GioAbq/IDisposableAnalyzers.Reloaded) by Jan Abramek, one of them including upstream pull request [#574](https://github.com/DotNetAnalyzers/IDisposableAnalyzers/pull/574) by [Corniel](https://github.com/Corniel).
* The support for types that implement only `IAsyncDisposable` starts from a fix by [Bouke Haarsma](https://github.com/Bouke) in [his fork](https://github.com/Bouke/IDisposableAnalyzers/tree/async-disposable).
* The handling of `CancellationToken.Register` answers an issue raised by [ycherkes](https://github.com/ycherkes) in [his fork](https://github.com/ycherkes/IDisposableAnalyzers/tree/ycherkes/fix-cancellation-token-registration).

The analyzers depend on [Gu.Roslyn.Extensions](https://github.com/GuOrg/Gu.Roslyn.Extensions), also by Johan Larsson and no longer maintained. Its source is now part of this repository.

## Current status

The analyzers find real bugs, but they cannot be perfect: whether a value must be disposed is a hard question to answer in general, and they improve one test case at a time. Please open an [issue](https://github.com/dlebansais/IDisposableAnalyzers/issues) with a code sample for a missing or a wrong warning.

## License

MIT, see [LICENSE](LICENSE).
