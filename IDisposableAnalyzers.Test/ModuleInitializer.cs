namespace IDisposableAnalyzers.Test;

using System.Linq;
using System.Runtime.CompilerServices;
using Gu.Roslyn.Asserts;

internal static class ModuleInitializer
{
    [ModuleInitializer]
    internal static void Initialize()
    {
        Settings.Default = Settings.Default.WithMetadataReferences(
            MetadataReferences.Transitive(
                typeof(ModuleInitializer),
                typeof(System.Data.Entity.DbContext),
                typeof(System.Reactive.Disposables.CompositeDisposable),
                typeof(ReactiveUI.ReactiveObject),
                typeof(System.Windows.Controls.Control),
                typeof(System.Windows.Forms.Control),
                typeof(Microsoft.Extensions.DependencyInjection.ServiceCollection),
                typeof(Microsoft.VisualStudio.TestTools.UnitTesting.TestContext),
                typeof(NUnit.Framework.Legacy.ClassicAssert),
                typeof(Gu.Wpf.Reactive.ConditionRelayCommand),
                typeof(Gu.Inject.RebindExtensions),
                typeof(Moq.Mock<>),
                typeof(Ninject.StandardKernel)));

        // ReactiveUI 28 removed DisposableMixins: a compiled stand-in keeps the DisposeWith of older versions.
        Settings.Default = Settings.Default.WithMetadataReferences(x => x.Append(DisposableMixinsStandIn.Reference));

        // Like the .NET SDK, ignore the version mismatch of framework assemblies referenced by libraries built for older frameworks.
        Settings.Default = Settings.Default.WithCompilationOptions(x => x.WithSuppressedDiagnostics("CS1701", "CS1702"));
    }
}
