namespace IDisposableAnalyzers;

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

using Gu.Roslyn.AnalyzerExtensions;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
internal class FieldAndPropertyDeclarationAnalyzer : DiagnosticAnalyzer
{
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = ImmutableArray.Create(
        Descriptors.IDISP002DisposeMember,
        Descriptors.IDISP006ImplementIDisposable,
        Descriptors.IDISP008DoNotMixInjectedAndCreatedForMember);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(start =>
        {
            OwnershipTransfer.Register(start.Compilation, start.Options, start.CancellationToken);
            start.RegisterSyntaxNodeAction(c => HandleField(c), SyntaxKind.FieldDeclaration);
            start.RegisterSyntaxNodeAction(c => HandleProperty(c), SyntaxKind.PropertyDeclaration);
            start.RegisterSyntaxNodeAction(c => HandlePrimaryConstructorParameter(c), SyntaxKind.Parameter);
        });
    }

    private static void HandleField(SyntaxNodeAnalysisContext context)
    {
        if (!context.IsExcludedFromAnalysis() &&
            context.ContainingSymbol is IFieldSymbol { IsStatic: false, IsConst: false } field &&
            context.Node is FieldDeclarationSyntax declaration)
        {
            if (Disposable.IsTupleMember(field.Type))
            {
                HandleTupleMember(context, new FieldOrProperty(field));
            }
            else if (Disposable.IsPotentiallyAssignableFrom(field.Type, context.Compilation))
            {
                HandleFieldOrProperty(context, new FieldOrProperty(field));
            }
        }
    }

    private static void HandleProperty(SyntaxNodeAnalysisContext context)
    {
        // The implementing part of a partial property is skipped, its defining part is analyzed instead.
        if (!context.IsExcludedFromAnalysis() &&
            context.ContainingSymbol is IPropertySymbol { IsStatic: false, IsIndexer: false, PartialDefinitionPart: null } property &&
            context.Node is PropertyDeclarationSyntax declaration &&
            (IsAutoProperty(declaration) || HasFieldKeywordBackingField(property)))
        {
            if (Disposable.IsTupleMember(property.Type))
            {
                HandleTupleMember(context, new FieldOrProperty(property));
            }
            else if (Disposable.IsPotentiallyAssignableFrom(property.Type, context.Compilation))
            {
                HandleFieldOrProperty(context, new FieldOrProperty(property));
            }
        }

        static bool IsAutoProperty(PropertyDeclarationSyntax declaration)
        {
            return declaration is { AccessorList.Accessors: { } accessors } &&
                   accessors.FirstOrDefault() is { Body: null, ExpressionBody: null };
        }

        // A property whose accessors use the field keyword has a backing field like an auto-property.
        static bool HasFieldKeywordBackingField(IPropertySymbol property)
        {
            return !property.IsAbstract &&
                   property.IsAutoProperty();
        }
    }

    private static void HandleFieldOrProperty(SyntaxNodeAnalysisContext context, FieldOrProperty member)
    {
        using var walker = AssignedValueWalker.Borrow(member.Symbol, context.SemanticModel, context.CancellationToken);
        using var recursive = RecursiveValues.Borrow(walker.Values, context.SemanticModel, context.CancellationToken);
        var isAcquiring = IsAcquiring(member, context.Compilation);
        if (isAcquiring ||
            Disposable.IsAnyCreation(recursive, context.SemanticModel, context.CancellationToken))
        {
            if (InitializeAndCleanup.IsAssignedInInitialize(member, context.SemanticModel, context.CancellationToken, out _, out var initialize))
            {
                if (InitializeAndCleanup.IsDisposedInFixtureDispose(member, initialize, context.SemanticModel, context.CancellationToken))
                {
                    return;
                }

                if (InitializeAndCleanup.FindCleanup(initialize, context.SemanticModel, context.CancellationToken) is { } cleanup)
                {
                    if (!DisposableMember.IsDisposed(member, cleanup, context.SemanticModel, context.CancellationToken))
                    {
                        context.ReportDiagnostic(
                            Diagnostic.Create(
                                Descriptors.IDISP002DisposeMember,
                                context.Node.GetLocation(),
                                additionalLocations: new[] { cleanup.GetLocation() }));
                    }
                }
                else
                {
                    context.ReportDiagnostic(Diagnostic.Create(Descriptors.IDISP002DisposeMember, context.Node.GetLocation()));
                }
            }
            else if (Disposable.IsAnyCachedOrInjected(recursive, context.SemanticModel, context.CancellationToken))
            {
                context.ReportDiagnostic(Diagnostic.Create(Descriptors.IDISP008DoNotMixInjectedAndCreatedForMember, context.Node.GetLocation()));
            }
            else if (InitializeAndCleanup.IsGivenValueInInitializeAndDisposed(member, context.SemanticModel, context.CancellationToken))
            {
                return;
            }
            else if (!isAcquiring && IsMutableFromOutside(member))
            {
                context.ReportDiagnostic(Diagnostic.Create(Descriptors.IDISP008DoNotMixInjectedAndCreatedForMember, context.Node.GetLocation()));
            }
            else if (!Disposable.StoresAny(recursive, member.ContainingType, context.SemanticModel, context.CancellationToken))
            {
                ReportUndisposed(
                    context,
                    member.ContainingType,
                    isAsyncOnly: () => Disposable.IsAsyncOnly(member, context.SemanticModel, context.CancellationToken),
                    isDisposedInType: () => DisposableMember.IsDisposed(member, member.ContainingType, context.SemanticModel, context.CancellationToken),
                    isDisposedIn: x => DisposableMember.IsDisposed(member, x, context.SemanticModel, context.CancellationToken));
            }
        }
    }

    // A parameter of a primary constructor that acquires ownership is stored in the property the compiler declares for a positional record, or in the instance when a member captures it.
    private static void HandlePrimaryConstructorParameter(SyntaxNodeAnalysisContext context)
    {
        if (context.Node is not ParameterSyntax { Parent.Parent: TypeDeclarationSyntax } declaration ||
            context.IsExcludedFromAnalysis() ||
            context.SemanticModel.GetDeclaredSymbol(declaration, context.CancellationToken) is not { ContainingSymbol: IMethodSymbol } parameter)
        {
            return;
        }

        if (Disposable.InitializesPositionalProperty(parameter, context.CancellationToken, out var positionalProperty))
        {
            if (IsAcquiring(positionalProperty, context.Compilation) &&
                !PrimaryConstructorParameter.IsPassedToBase(parameter, context.SemanticModel, context.CancellationToken))
            {
                if (Disposable.IsTupleMember(positionalProperty.Type))
                {
                    HandleTupleMember(context, positionalProperty);
                }
                else if (Disposable.IsPotentiallyAssignableFrom(positionalProperty.Type, context.Compilation))
                {
                    HandleFieldOrProperty(context, positionalProperty);
                }
            }
        }
        else if (OwnershipTransfer.IsTransferred(parameter, context.Compilation) &&
                 !Disposable.IsTupleMember(parameter.Type) &&
                 Disposable.IsPotentiallyAssignableFrom(parameter.Type, context.Compilation) &&
                 PrimaryConstructorParameter.IsOnlyCaptured(parameter, context.SemanticModel, context.CancellationToken))
        {
            ReportUndisposed(
                context,
                parameter.ContainingType,
                isAsyncOnly: () => Disposable.IsAsyncOnly(parameter.Type, context.Compilation),
                isDisposedInType: () => IsDisposedInType(),
                isDisposedIn: x => IsDisposedIn(x));
        }

        bool IsDisposedInType()
        {
            using var walker = DisposeWalker.Borrow(parameter.ContainingType, context.SemanticModel, context.CancellationToken);
            return walker.IsMemberDisposed(parameter);
        }

        bool IsDisposedIn(MethodDeclarationSyntax method)
        {
            using var walker = DisposeWalker.Borrow(method, context.SemanticModel, context.CancellationToken);
            return walker.IsMemberDisposed(parameter);
        }
    }

    // Reports a value that the type owns and does not dispose, on the declaration that is analyzed.
    private static void ReportUndisposed(SyntaxNodeAnalysisContext context, INamedTypeSymbol containingType, Func<bool> isAsyncOnly, Func<bool> isDisposedInType, Func<MethodDeclarationSyntax, bool> isDisposedIn)
    {
        if (InitializeAndCleanup.InstanceCleanups(containingType, context.CancellationToken).Any(x => isDisposedIn(x)))
        {
            return;
        }

        // DisposeAsyncCore is enough for a member that implements only IAsyncDisposable, and when Dispose cannot be called.
        // For another member, Dispose or the override of Dispose(bool) must dispose it.
        var disposeAsync = DisposeMethod.FindDisposeAsync(containingType, context.Compilation, Search.TopLevel);
        if (DisposeMethod.FindDisposeAsyncCore(containingType, context.SemanticModel, context.CancellationToken) is { } disposeAsyncCore &&
            (!containingType.IsAssignableTo(KnownSymbols.IDisposable, context.Compilation) || isAsyncOnly()))
        {
            if (isDisposedInType() ||
                IsDisposedInCleanup())
            {
                return;
            }

            disposeAsync = disposeAsyncCore;
        }

        if (disposeAsync is { } &&
            !IsDisposedInMethod(disposeAsync))
        {
            context.ReportDiagnostic(
                Diagnostic.Create(
                    Descriptors.IDISP002DisposeMember,
                    context.Node.GetLocation(),
                    additionalLocations: disposeAsync.Locations));
        }

        // A member that implements only IAsyncDisposable is disposed in DisposeAsync, it cannot be disposed in Dispose without blocking.
        if (DisposeMethod.FindFirst(containingType, context.Compilation, Search.TopLevel) is { } dispose &&
            !(disposeAsync is { } && isAsyncOnly()) &&
            !IsDisposedInMethod(dispose))
        {
            dispose = DisposeMethod.FindVirtual(containingType, context.Compilation, Search.TopLevel) ?? dispose;
            context.ReportDiagnostic(
                Diagnostic.Create(
                    Descriptors.IDISP002DisposeMember,
                    context.Node.GetLocation(),
                    additionalLocations: dispose.Locations));
        }

        if (!isDisposedInType() &&
            !IsDisposedInCleanup() &&
            DisposeMethod.FindFirst(containingType, context.Compilation, Search.TopLevel) is null &&
            disposeAsync is null)
        {
            context.ReportDiagnostic(
                Diagnostic.Create(
                    Descriptors.IDISP006ImplementIDisposable,
                    context.Node.GetLocation(),
                    isAsyncOnly() ? "IAsyncDisposable" : "IDisposable"));
        }

        bool IsDisposedInMethod(IMethodSymbol method)
        {
            return method.TrySingleMethodDeclaration(context.CancellationToken, out var declaration) &&
                   isDisposedIn(declaration);
        }

        bool IsDisposedInCleanup()
        {
            return InitializeAndCleanup.FindStopAsync(containingType, context.SemanticModel, context.CancellationToken) is { } stopAsync &&
                   isDisposedIn(stopAsync);
        }
    }

    // A tuple is syntax for several members: each created element must be disposed, with the same rules as an ordinary member.
    private static void HandleTupleMember(SyntaxNodeAnalysisContext context, FieldOrProperty fieldOrProperty)
    {
        var created = Disposable.CreatedTupleElements(fieldOrProperty, context.SemanticModel, context.CancellationToken, out var isMixed);
        if (created.Count == 0 ||
            fieldOrProperty.Type is not INamedTypeSymbol tupleType)
        {
            return;
        }

        if (InitializeAndCleanup.IsAssignedInInitialize(fieldOrProperty, context.SemanticModel, context.CancellationToken, out _, out var initialize) ||
            Disposable.IsTupleElementAssignedInInitialize(fieldOrProperty, context.SemanticModel, context.CancellationToken, out initialize))
        {
            if (IsDisposedInFixtureDispose(initialize))
            {
                return;
            }

            if (InitializeAndCleanup.FindCleanup(initialize, context.SemanticModel, context.CancellationToken) is { } cleanup)
            {
                using var walker = DisposeWalker.Borrow(cleanup, context.SemanticModel, context.CancellationToken);
                if (Undisposed(created, walker).Count > 0)
                {
                    context.ReportDiagnostic(
                        Diagnostic.Create(
                            Descriptors.IDISP002DisposeMember,
                            context.Node.GetLocation(),
                            additionalLocations: new[] { cleanup.GetLocation() }));
                }
            }
            else
            {
                context.ReportDiagnostic(Diagnostic.Create(Descriptors.IDISP002DisposeMember, context.Node.GetLocation()));
            }
        }
        else if (isMixed ||
                 (!IsAcquiring(fieldOrProperty, context.Compilation) && IsMutableFromOutside(fieldOrProperty)))
        {
            context.ReportDiagnostic(Diagnostic.Create(Descriptors.IDISP008DoNotMixInjectedAndCreatedForMember, context.Node.GetLocation()));
        }
        else if (!InitializeAndCleanup.InstanceCleanups(fieldOrProperty.ContainingType, context.CancellationToken).Any(x => IsDisposedInCleanup(x)))
        {
            var disposeAsyncCore = DisposeMethod.FindDisposeAsyncCore(fieldOrProperty.ContainingType, context.SemanticModel, context.CancellationToken);
            var disposeAsync = disposeAsyncCore ?? DisposeMethod.FindDisposeAsync(fieldOrProperty.ContainingType, context.Compilation, Search.TopLevel);
            var isAsyncDisposeEnough = disposeAsyncCore is { } &&
                                       !fieldOrProperty.ContainingType.IsAssignableTo(KnownSymbols.IDisposable, context.Compilation);

            // An element that implements only IAsyncDisposable is disposed in DisposeAsync, it cannot be disposed in Dispose without blocking.
            var disposedAsynchronously = new List<int>();
            var disposedSynchronously = new List<int>();
            foreach (var position in created)
            {
                if (disposeAsync is { } &&
                    (isAsyncDisposeEnough || Disposable.IsTupleElementAsyncOnly(tupleType, position, context.Compilation)))
                {
                    disposedAsynchronously.Add(position);
                }
                else
                {
                    disposedSynchronously.Add(position);
                }
            }

            if (disposeAsync is { } &&
                IsAnyUndisposedIn(disposeAsync, disposeAsyncCore is { } ? disposedAsynchronously : created) &&
                (disposeAsyncCore is null || (IsAnyUndisposedInType(disposedAsynchronously) && !IsDisposedInStopAsync())))
            {
                context.ReportDiagnostic(
                    Diagnostic.Create(
                        Descriptors.IDISP002DisposeMember,
                        context.Node.GetLocation(),
                        additionalLocations: disposeAsync.Locations));
            }

            var dispose = DisposeMethod.FindFirst(fieldOrProperty.ContainingType, context.Compilation, Search.TopLevel);
            if (dispose is { } &&
                IsAnyUndisposedIn(dispose, disposedSynchronously))
            {
                context.ReportDiagnostic(
                    Diagnostic.Create(
                        Descriptors.IDISP002DisposeMember,
                        context.Node.GetLocation(),
                        additionalLocations: (DisposeMethod.FindVirtual(fieldOrProperty.ContainingType, context.Compilation, Search.TopLevel) ?? dispose).Locations));
            }

            if (dispose is null &&
                (disposeAsync is null || disposeAsyncCore is { }) &&
                IsAnyUndisposedInType(disposedSynchronously) &&
                !IsDisposedInStopAsync())
            {
                context.ReportDiagnostic(
                    Diagnostic.Create(
                        Descriptors.IDISP006ImplementIDisposable,
                        context.Node.GetLocation(),
                        Disposable.AreTupleElementsAsyncOnly(fieldOrProperty, disposedSynchronously, context.Compilation) ? "IAsyncDisposable" : "IDisposable"));
            }
        }

        List<int> Undisposed(IReadOnlyList<int> positions, DisposeWalker walker)
        {
            return Disposable.UndisposedTupleElements(fieldOrProperty, positions, walker, context.SemanticModel, context.CancellationToken);
        }

        bool IsAnyUndisposedIn(IMethodSymbol method, IReadOnlyList<int> positions)
        {
            using var walker = DisposeWalker.Borrow(method, context.SemanticModel, context.CancellationToken);
            return Undisposed(positions, walker).Count > 0;
        }

        bool IsAnyUndisposedInType(IReadOnlyList<int> positions)
        {
            using var walker = DisposeWalker.Borrow(fieldOrProperty.ContainingType, context.SemanticModel, context.CancellationToken);
            return Undisposed(positions, walker).Count > 0;
        }

        bool IsDisposedInStopAsync()
        {
            return InitializeAndCleanup.FindStopAsync(fieldOrProperty.ContainingType, context.SemanticModel, context.CancellationToken) is { } stopAsync &&
                   IsDisposedInCleanup(stopAsync);
        }

        bool IsDisposedInCleanup(MethodDeclarationSyntax cleanup)
        {
            using var walker = DisposeWalker.Borrow(cleanup, context.SemanticModel, context.CancellationToken);
            return Undisposed(created, walker).Count == 0;
        }

        // The framework disposes the instance once, so it is a valid cleanup for a method that it calls once for each instance.
        bool IsDisposedInFixtureDispose(MethodDeclarationSyntax initialize)
        {
            return InitializeAndCleanup.IsInitializeOfInstance(initialize, context.SemanticModel, context.CancellationToken) &&
                   (IsDisposedIn(DisposeMethod.FindFirst(fieldOrProperty.ContainingType, context.Compilation, Search.TopLevel)) ||
                    IsDisposedIn(DisposeMethod.FindDisposeAsync(fieldOrProperty.ContainingType, context.Compilation, Search.TopLevel)) ||
                    IsDisposedIn(DisposeMethod.FindDisposeAsyncCore(fieldOrProperty.ContainingType, context.SemanticModel, context.CancellationToken)));

            bool IsDisposedIn(IMethodSymbol? dispose)
            {
                return dispose is { } &&
                       !IsAnyUndisposedIn(dispose, created);
            }
        }
    }

    // The values that others assign to the property are handed over to the instance, so they are not mixed with those it creates.
    private static bool IsAcquiring(FieldOrProperty fieldOrProperty, Compilation compilation)
    {
        return fieldOrProperty.Symbol is IPropertySymbol property &&
               OwnershipTransfer.IsAcquiringStorage(property, compilation);
    }

    private static bool IsMutableFromOutside(FieldOrProperty fieldOrProperty)
    {
        return fieldOrProperty.Symbol switch
        {
            IFieldSymbol { IsReadOnly: true } => false,
            IFieldSymbol field
            => IsAccessible(field.DeclaredAccessibility, field.ContainingType),
            IPropertySymbol property
            => IsAccessible(property.DeclaredAccessibility, property.ContainingType) &&
               property.SetMethod is { } set &&
               IsAccessible(set.DeclaredAccessibility, property.ContainingType),
            _ => throw new InvalidOperationException("Should not get here."),
        };

        static bool IsAccessible(Accessibility accessibility, INamedTypeSymbol containingType)
        {
            return accessibility switch
            {
                Accessibility.Private => false,
                Accessibility.Protected => !containingType.IsSealed,
                Accessibility.Internal => true,
                Accessibility.ProtectedOrInternal => true,
                Accessibility.ProtectedAndInternal => true,
                Accessibility.Public => true,
                _ => throw new ArgumentOutOfRangeException(nameof(accessibility), accessibility, "Unhandled accessibility"),
            };
        }
    }
}
