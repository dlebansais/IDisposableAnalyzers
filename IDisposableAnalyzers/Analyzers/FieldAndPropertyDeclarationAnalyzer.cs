namespace IDisposableAnalyzers;

using System;
using System.Collections.Generic;
using System.Collections.Immutable;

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
                HandleTupleMember(context, new FieldOrPropertyAndDeclaration(field, declaration));
            }
            else if (Disposable.IsPotentiallyAssignableFrom(field.Type, context.Compilation))
            {
                HandleFieldOrProperty(context, new FieldOrPropertyAndDeclaration(field, declaration));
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
                HandleTupleMember(context, new FieldOrPropertyAndDeclaration(property, declaration));
            }
            else if (Disposable.IsPotentiallyAssignableFrom(property.Type, context.Compilation))
            {
                HandleFieldOrProperty(context, new FieldOrPropertyAndDeclaration(property, declaration));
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

    private static void HandleFieldOrProperty(SyntaxNodeAnalysisContext context, FieldOrPropertyAndDeclaration member)
    {
        using var walker = AssignedValueWalker.Borrow(member.FieldOrProperty.Symbol, context.SemanticModel, context.CancellationToken);
        using var recursive = RecursiveValues.Borrow(walker.Values, context.SemanticModel, context.CancellationToken);
        var isAcquiring = IsAcquiring(member.FieldOrProperty, context.Compilation);
        if (isAcquiring ||
            Disposable.IsAnyCreation(recursive, context.SemanticModel, context.CancellationToken))
        {
            if (InitializeAndCleanup.IsAssignedInInitialize(member, context.SemanticModel, context.CancellationToken, out _, out var initialize))
            {
                if (InitializeAndCleanup.IsDisposedInFixtureDispose(member.FieldOrProperty, initialize, context.SemanticModel, context.CancellationToken))
                {
                    return;
                }

                if (InitializeAndCleanup.FindCleanup(initialize, context.SemanticModel, context.CancellationToken) is { } cleanup)
                {
                    if (!DisposableMember.IsDisposed(member.FieldOrProperty, cleanup, context.SemanticModel, context.CancellationToken))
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
            else if (Disposable.IsAnyCachedOrInjected(recursive, context.SemanticModel, context.CancellationToken) ||
                     (!isAcquiring && IsMutableFromOutside(member.FieldOrProperty)))
            {
                context.ReportDiagnostic(Diagnostic.Create(Descriptors.IDISP008DoNotMixInjectedAndCreatedForMember, context.Node.GetLocation()));
            }
            else if (!Disposable.StoresAny(recursive, member.FieldOrProperty.ContainingType, context.SemanticModel, context.CancellationToken))
            {
                var disposeAsync = DisposeMethod.FindDisposeAsync(member.FieldOrProperty.ContainingType, context.Compilation, Search.TopLevel);
                if (disposeAsync is { } &&
                    !DisposableMember.IsDisposed(member.FieldOrProperty, disposeAsync, context.SemanticModel, context.CancellationToken))
                {
                    context.ReportDiagnostic(
                        Diagnostic.Create(
                            Descriptors.IDISP002DisposeMember,
                            context.Node.GetLocation(),
                            additionalLocations: disposeAsync.Locations));
                }

                // A member that implements only IAsyncDisposable is disposed in DisposeAsync, it cannot be disposed in Dispose without blocking.
                if (DisposeMethod.FindFirst(member.FieldOrProperty.ContainingType, context.Compilation, Search.TopLevel) is { } dispose &&
                    !(disposeAsync is { } && Disposable.IsAsyncOnly(member.FieldOrProperty, context.SemanticModel, context.CancellationToken)) &&
                    !DisposableMember.IsDisposed(member.FieldOrProperty, dispose, context.SemanticModel, context.CancellationToken))
                {
                    dispose = DisposeMethod.FindVirtual(member.FieldOrProperty.ContainingType, context.Compilation, Search.TopLevel) ?? dispose;
                    context.ReportDiagnostic(
                        Diagnostic.Create(
                            Descriptors.IDISP002DisposeMember,
                            context.Node.GetLocation(),
                            additionalLocations: dispose.Locations));
                }

                if (!DisposableMember.IsDisposed(member, context.SemanticModel, context.CancellationToken) &&
                    !IsDisposedInCleanup() &&
                    DisposeMethod.FindFirst(member.FieldOrProperty.ContainingType, context.Compilation, Search.TopLevel) is null &&
                    disposeAsync is null)
                {
                    context.ReportDiagnostic(
                        Diagnostic.Create(
                            Descriptors.IDISP006ImplementIDisposable,
                            member.Declaration.GetLocation(),
                            Disposable.IsAsyncOnly(member.FieldOrProperty, context.SemanticModel, context.CancellationToken) ? "IAsyncDisposable" : "IDisposable"));
                }

                bool IsDisposedInCleanup()
                {
                    return InitializeAndCleanup.FindStopAsync(member.FieldOrProperty.ContainingType, context.SemanticModel, context.CancellationToken) is { } stopAsync &&
                           DisposableMember.IsDisposed(member.FieldOrProperty, stopAsync, context.SemanticModel, context.CancellationToken);
                }
            }
        }
    }

    // A tuple is syntax for several members: each created element must be disposed, with the same rules as an ordinary member.
    private static void HandleTupleMember(SyntaxNodeAnalysisContext context, FieldOrPropertyAndDeclaration member)
    {
        var fieldOrProperty = member.FieldOrProperty;
        var created = Disposable.CreatedTupleElements(fieldOrProperty, context.SemanticModel, context.CancellationToken, out var isMixed);
        if (created.Count == 0 ||
            fieldOrProperty.Type is not INamedTypeSymbol tupleType)
        {
            return;
        }

        if (InitializeAndCleanup.IsAssignedInInitialize(member, context.SemanticModel, context.CancellationToken, out _, out var initialize) ||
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
        else
        {
            var disposeAsync = DisposeMethod.FindDisposeAsync(fieldOrProperty.ContainingType, context.Compilation, Search.TopLevel);
            if (disposeAsync is { } &&
                IsAnyUndisposedIn(disposeAsync, created))
            {
                context.ReportDiagnostic(
                    Diagnostic.Create(
                        Descriptors.IDISP002DisposeMember,
                        context.Node.GetLocation(),
                        additionalLocations: disposeAsync.Locations));
            }

            // An element that implements only IAsyncDisposable is disposed in DisposeAsync, it cannot be disposed in Dispose without blocking.
            var disposedSynchronously = new List<int>();
            foreach (var position in created)
            {
                if (disposeAsync is null ||
                    !Disposable.IsTupleElementAsyncOnly(tupleType, position, context.Compilation))
                {
                    disposedSynchronously.Add(position);
                }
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
                disposeAsync is null &&
                IsAnyUndisposedInType() &&
                !IsDisposedInStopAsync())
            {
                context.ReportDiagnostic(
                    Diagnostic.Create(
                        Descriptors.IDISP006ImplementIDisposable,
                        member.Declaration.GetLocation(),
                        Disposable.AreTupleElementsAsyncOnly(fieldOrProperty, created, context.Compilation) ? "IAsyncDisposable" : "IDisposable"));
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

        bool IsAnyUndisposedInType()
        {
            using var walker = DisposeWalker.Borrow(fieldOrProperty.ContainingType, context.SemanticModel, context.CancellationToken);
            return Undisposed(created, walker).Count > 0;
        }

        bool IsDisposedInStopAsync()
        {
            if (InitializeAndCleanup.FindStopAsync(fieldOrProperty.ContainingType, context.SemanticModel, context.CancellationToken) is { } stopAsync)
            {
                using var walker = DisposeWalker.Borrow(stopAsync, context.SemanticModel, context.CancellationToken);
                return Undisposed(created, walker).Count == 0;
            }

            return false;
        }

        // NUnit disposes a fixture that implements IDisposable or IAsyncDisposable once, after OneTimeTearDown, so it is a valid cleanup for OneTimeSetUp.
        bool IsDisposedInFixtureDispose(MethodDeclarationSyntax initialize)
        {
            return Gu.Roslyn.AnalyzerExtensions.Attribute.TryFind(initialize, KnownSymbols.NUnit.OneTimeSetUpAttribute, context.SemanticModel, context.CancellationToken, out _) &&
                   (IsDisposedIn(DisposeMethod.FindFirst(fieldOrProperty.ContainingType, context.Compilation, Search.TopLevel)) ||
                    IsDisposedIn(DisposeMethod.FindDisposeAsync(fieldOrProperty.ContainingType, context.Compilation, Search.TopLevel)));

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
