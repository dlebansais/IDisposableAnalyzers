namespace IDisposableAnalyzers.Test;

using System.Linq;
using Gu.Roslyn.Asserts;

internal static class LibrarySettings
{
    internal static readonly Settings Reactive = new(
        Settings.Default.CompilationOptions.WithSuppressedDiagnostics("CS1701"),
        Settings.Default.ParseOptions,
        new MetadataReferencesCollection(
            MetadataReferences.Transitive(
                typeof(System.Reactive.Disposables.CompositeDisposable),
                typeof(ReactiveUI.ReactiveObject),
                typeof(Gu.Wpf.Reactive.ConditionRelayCommand))
            .Append(DisposableMixinsStandIn.Reference)));
}
