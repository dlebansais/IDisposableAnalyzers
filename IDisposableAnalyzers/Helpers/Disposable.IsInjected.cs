namespace IDisposableAnalyzers;

using System.Linq;
using System.Threading;

using Gu.Roslyn.AnalyzerExtensions;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

internal static partial class Disposable
{
    internal static bool IsCachedOrInjectedOnly(ExpressionSyntax value, ExpressionSyntax location, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        if (ConfiguredDisposable(value, semanticModel, cancellationToken) is { } configured)
        {
            return IsCachedOrInjectedOnly(configured, location, semanticModel, cancellationToken);
        }

        if (IsCreatedByConversion(value, semanticModel, cancellationToken))
        {
            return false;
        }

        if (semanticModel.TryGetSymbol(value, cancellationToken, out var symbol))
        {
            switch (symbol)
            {
                case IFieldSymbol { IsStatic: true }:
                    return true;
                case IPropertySymbol { IsStatic: true } property:
                    return !IsStructCopyOfLibrary(property) &&
                           !IsCreatingOnEachRead(property, semanticModel, cancellationToken);

                // The values assigned by its type are not the only ones that the property holds: the instance acquires ownership of the others.
                case IPropertySymbol property when OwnershipTransfer.IsAcquiringStorage(property, semanticModel.Compilation):
                    return false;
            }

            using var walker = AssignedValueWalker.Borrow(symbol, location, semanticModel, cancellationToken);
            if (walker.Values.Count == 0)
            {
                return value switch
                {
                    IdentifierNameSyntax { Parent: MemberAccessExpressionSyntax { Expression: { } parent, Name: { } name } }
                        when value == name &&
                             parent is not InstanceExpressionSyntax
                        => IsCachedOrInjectedOnly(parent, location, semanticModel, cancellationToken),
                    IdentifierNameSyntax { Parent: MemberBindingExpressionSyntax { Parent: MemberAccessExpressionSyntax { Parent: InvocationExpressionSyntax { Parent: ConditionalAccessExpressionSyntax { Expression: { } parent, Parent: ExpressionStatementSyntax _ } } } } }
                        => IsCachedOrInjectedOnly(parent, location, semanticModel, cancellationToken),
                    IdentifierNameSyntax { Parent: MemberBindingExpressionSyntax { Parent: ConditionalAccessExpressionSyntax { Parent: ConditionalAccessExpressionSyntax { Expression: { } parent, Parent: ExpressionStatementSyntax _ } } } }
                        => IsCachedOrInjectedOnly(parent, location, semanticModel, cancellationToken),
                    _ => IsInjectedCore(symbol, value, semanticModel, cancellationToken),
                };
            }

            using var recursive = RecursiveValues.Borrow(walker.Values, semanticModel, cancellationToken);
            return IsAnyCachedOrInjected(recursive, semanticModel, cancellationToken) &&
                   !IsAnyCreation(recursive, semanticModel, cancellationToken);
        }

        return false;
    }

    // A static method of the type that declares a static member manages its value: it can dispose it, for example before it assigns another one.
    internal static bool IsStaticMemberManagedBy(ISymbol? containingSymbol, ExpressionSyntax disposed, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        if (containingSymbol is not { IsStatic: true } ||
            semanticModel.GetSymbolSafe(ConfiguredDisposable(disposed, semanticModel, cancellationToken) ?? disposed, cancellationToken) is not { IsStatic: true } member ||
            member is not (IFieldSymbol or IPropertySymbol))
        {
            return false;
        }

        for (var type = containingSymbol.ContainingType; type is not null; type = type.ContainingType)
        {
            if (SymbolEqualityComparer.Default.Equals(type.OriginalDefinition, member.ContainingType?.OriginalDefinition))
            {
                return true;
            }
        }

        return false;
    }

    internal static bool IsCachedOrInjected(ExpressionSyntax value, ExpressionSyntax location, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        if (semanticModel.TryGetSymbol(value, cancellationToken, out var symbol))
        {
            if (IsInjectedCore(symbol, value, semanticModel, cancellationToken))
            {
                return true;
            }

            return IsAssignedWithInjected(symbol, location, semanticModel, cancellationToken);
        }

        return false;
    }

    internal static bool IsAnyCachedOrInjected(RecursiveValues values, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        if (values.IsEmpty)
        {
            return false;
        }

        values.Reset();
        while (values.MoveNext())
        {
            if (IsCreatedByConversion(values.Current, semanticModel, cancellationToken))
            {
                continue;
            }

            if (values.Current is ElementAccessExpressionSyntax elementAccess &&
                semanticModel.TryGetSymbol(elementAccess.Expression, cancellationToken, out var symbol))
            {
                if (IsInjectedCore(symbol, values.Current, semanticModel, cancellationToken))
                {
                    return true;
                }

                using var walker = AssignedValueWalker.Borrow(values.Current, semanticModel, cancellationToken);
                using var recursive = RecursiveValues.Borrow(walker.Values, semanticModel, cancellationToken);
                if (IsAnyCachedOrInjected(recursive, semanticModel, cancellationToken))
                {
                    return true;
                }
            }
            else if (semanticModel.TryGetSymbol(values.Current, cancellationToken, out symbol))
            {
                if (IsInjectedCore(symbol, values.Current, semanticModel, cancellationToken))
                {
                    return true;
                }
            }
        }

        return false;
    }

    internal static bool IsAssignedWithInjected(ISymbol symbol, ExpressionSyntax location, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        using var walker = AssignedValueWalker.Borrow(symbol, location, semanticModel, cancellationToken);
        using var recursive = RecursiveValues.Borrow(walker.Values, semanticModel, cancellationToken);
        return IsAnyCachedOrInjected(recursive, semanticModel, cancellationToken);
    }

    // An await using over x.ConfigureAwait(...) disposes x.
    private static ExpressionSyntax? ConfiguredDisposable(ExpressionSyntax value, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        return value is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Expression: { } receiver }, ArgumentList.Arguments.Count: 1 } invocation &&
               invocation.IsSymbol(KnownSymbols.TaskAsyncEnumerableExtensions.ConfigureAwait, semanticModel, cancellationToken)
                   ? receiver
                   : null;
    }

    // A static property of a library that returns a struct by value gives each reader its own copy. A settable one holds a value that other code also reads.
    private static bool IsStructCopyOfLibrary(IPropertySymbol property)
    {
        return property is { IsStatic: true, Type.IsValueType: true, RefKind: RefKind.None, SetMethod: null, DeclaringSyntaxReferences.IsEmpty: true };
    }

    // A computed property that only returns values it creates and does not keep, or default, gives each reader its own value. One that can also return an existing value may share the one it creates.
    private static bool IsCreatingOnEachRead(IPropertySymbol property, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        if (property.IsAutoProperty() ||
            !property.TrySingleDeclaration(cancellationToken, out SyntaxNode? declaration))
        {
            return false;
        }

        using var walker = Gu.Roslyn.AnalyzerExtensions.ReturnValueWalker.Borrow(declaration);
        foreach (var returnValue in walker.ReturnValues)
        {
            if (!IsCreatedOrDefault(returnValue, semanticModel, cancellationToken) ||
                IsKept(returnValue))
            {
                return false;
            }
        }

        return walker.ReturnValues.Count > 0;

        // A created value that is also stored, for example in a static field or a dictionary, is shared.
        bool IsKept(ExpressionSyntax returnValue)
        {
            using var recursion = Recursion.Borrow(property.ContainingType, semanticModel, cancellationToken);
            using var values = RecursiveValues.Borrow(new[] { returnValue }, semanticModel, cancellationToken);
            while (values.MoveNext())
            {
                if (Assigns(values.Current, Restart(recursion), out _) ||
                    Stores(values.Current, Restart(recursion), out _) ||
                    (AssignsRefParameter(values.Current, recursion) && PassesFieldByRef(recursion)))
                {
                    return true;
                }
            }

            return false;
        }

        static bool AssignsRefParameter(ExpressionSyntax value, Recursion recursion)
        {
            if (value.Parent is EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax declarator } &&
                recursion.SemanticModel.TryGetSymbol(declarator, recursion.CancellationToken, out ILocalSymbol? local))
            {
                using var usages = UsagesWalker.Borrow(new LocalOrParameter(local), recursion.SemanticModel, recursion.CancellationToken);
                return usages.Usages.Any(x => IsAssignedToRefParameter(x));
            }

            return IsAssignedToRefParameter(value);

            bool IsAssignedToRefParameter(ExpressionSyntax candidate)
            {
                return candidate.Parent is AssignmentExpressionSyntax { Left: { } left, Right: { } right } &&
                       right == candidate &&
                       recursion.SemanticModel.GetSymbolSafe(left, recursion.CancellationToken) is IParameterSymbol { RefKind: RefKind.Ref };
            }
        }

        // The method called by the property stores the value in a field, as in Get(ref cached).
        bool PassesFieldByRef(Recursion recursion)
        {
            return declaration.DescendantNodes()
                              .OfType<ArgumentSyntax>()
                              .Any(x => x.RefKindKeyword.IsKind(SyntaxKind.RefKeyword) &&
                                        recursion.SemanticModel.GetSymbolSafe(x.Expression, recursion.CancellationToken) is IFieldSymbol);
        }
    }

    // A returned expression without known values, such as a pattern variable, may be an existing value.
    private static bool IsCreatedOrDefault(ExpressionSyntax expression, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        using var values = RecursiveValues.Borrow(new[] { expression }, semanticModel, cancellationToken);
        var hasValue = false;
        while (values.MoveNext())
        {
            if (values.Current is not (DefaultExpressionSyntax or LiteralExpressionSyntax) &&
                !IsCreationCore(values.Current, semanticModel, cancellationToken))
            {
                return false;
            }

            hasValue = true;
        }

        return hasValue;
    }

    // An implicit user-defined conversion has no syntax node of its own: the symbol of the expression is the operand, such as an int, not the converted value.
    private static bool IsCreatedByConversion(ExpressionSyntax expression, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        if (semanticModel.SemanticModelFor(expression)?.GetConversion(expression, cancellationToken) is not { IsUserDefined: true, IsImplicit: true, MethodSymbol: { } method })
        {
            return false;
        }

        // Without source, the conversion of a value that is not disposable is assumed to create the disposable.
        return method.DeclaringSyntaxReferences.IsEmpty
            ? !IsPotentiallyAssignableFrom(method.Parameters[0].Type, semanticModel.Compilation)
            : IsCreation(expression, semanticModel, cancellationToken) ||
              IsCreatedOrDefault(expression, semanticModel, cancellationToken);
    }

    private static bool IsInjectedCore(ISymbol symbol, ExpressionSyntax location, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        if (symbol is ILocalSymbol)
        {
            return false;
        }

        if (symbol is IParameterSymbol parameter)
        {
            // The configuration declares that the method takes ownership of the instance passed to this parameter.
            return !OwnershipTransfer.IsTransferred(parameter, location, semanticModel, cancellationToken);
        }

        if (symbol is IFieldSymbol field)
        {
            if (field.IsStatic ||
                field.IsAbstract ||
                field.IsVirtual)
            {
                return true;
            }

            if (field.IsReadOnly)
            {
                return false;
            }

            return field.DeclaredAccessibility != Accessibility.Private;
        }

        if (symbol is IPropertySymbol property)
        {
            // The instance acquires ownership of the values assigned to the property.
            if (OwnershipTransfer.IsAcquiring(property, semanticModel.Compilation))
            {
                return false;
            }

            if (IsStructCopyOfLibrary(property))
            {
                return false;
            }

            if (property.IsStatic ||
                property.IsVirtual ||
                property.IsAbstract)
            {
                return true;
            }

            if (property.IsReadOnly ||
                property.SetMethod is null)
            {
                return false;
            }

            return property.DeclaredAccessibility != Accessibility.Private &&
                   property.SetMethod.DeclaredAccessibility != Accessibility.Private;
        }

        return false;
    }
}
