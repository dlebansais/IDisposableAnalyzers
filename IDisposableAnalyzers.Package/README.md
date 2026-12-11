# dlebansais.IDisposableAnalyzers

Roslyn analyzers and code fixes for `IDisposable` and `IAsyncDisposable`: they report created values that are never disposed, members a type should dispose, disposables used after being disposed, and more.

This is a fork of [IDisposableAnalyzers](https://github.com/DotNetAnalyzers/IDisposableAnalyzers) by Johan Larsson, which has not been updated since June 2024. It supports C# 14, Roslyn 5, .NET 10 and Visual Studio 2026.

## Installation

```bash
dotnet add package dlebansais.IDisposableAnalyzers
```

Version 5.x requires Visual Studio 2026 or the .NET 10 SDK. Remove the original `IDisposableAnalyzers` package if the project references it: both packages report the same rules, so every diagnostic would appear twice.

## Configuration

The severity of each rule can be set in an `.editorconfig` file:

```ini
[*.cs]
dotnet_diagnostic.IDISP004.severity = none
```

Parameters and properties that acquire ownership of the disposable passed to them are marked with the `[AcquireOwnership]` attribute, which the package adds to the project, or declared in an `IDisposableAnalyzers.json` file for code you cannot change. A library can use the attribute without being analyzed by setting `IDisposableAnalyzersAnalysis` to `false`. See [Ownership transfer](https://github.com/dlebansais/IDisposableAnalyzers/blob/master/documentation/OwnershipTransfer.md).

## More information

* [Rules and documentation](https://github.com/dlebansais/IDisposableAnalyzers#rules)
* [Release notes](https://github.com/dlebansais/IDisposableAnalyzers/blob/master/RELEASE_NOTES.md)
* [Issues](https://github.com/dlebansais/IDisposableAnalyzers/issues)
