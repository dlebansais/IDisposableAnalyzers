namespace IDisposableAnalyzers;

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Linq;
using System.Threading;

using Gu.Roslyn.AnalyzerExtensions;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

internal static partial class Disposable
{
    // A tuple is syntax for several variables: each created element is followed like a separate local, through the accesses to its element.
    internal static bool ShouldDisposeTupleElements(VariableDeclaratorSyntax declarator, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        var positions = declarator.Initializer is { Value: { } value }
            ? CreatedElementPositions(value, semanticModel, cancellationToken)
            : new List<int>();
        if (!semanticModel.TryGetSymbol(declarator, cancellationToken, out ILocalSymbol? local) ||
            (positions.Count == 0 && local.Type is not INamedTypeSymbol { IsTupleType: true }) ||
            !local.TryGetScope(cancellationToken, out var walkScope))
        {
            return false;
        }

        using var recursion = Recursion.Borrow(local.ContainingType, semanticModel, cancellationToken);
        using var walker = UsagesWalker.Borrow(local, walkScope, semanticModel, cancellationToken);
        AddAssignedElementPositions();
        var scope = LocalScope(declarator);
        foreach (var position in positions)
        {
            if (ShouldDispose(ElementUsages(position), () => scope, local.Name, creation: null, ShouldNotDisposeElement, recursion))
            {
                return true;
            }
        }

        return false;

        // An element of a value tuple is a variable: assigning a creation to pair.Item1 makes the element created, whatever the initializer put there.
        void AddAssignedElementPositions()
        {
            foreach (var usage in walker.Usages)
            {
                if (TryGetElement(usage, semanticModel, cancellationToken, out var element, out var position) &&
                    element.Parent is AssignmentExpressionSyntax { RawKind: (int)SyntaxKind.SimpleAssignmentExpression, Left: { } left, Right: { } right } &&
                    left == element &&
                    !positions.Contains(position) &&
                    IsCreation(right, semanticModel, cancellationToken))
                {
                    positions.Add(position);
                }
            }
        }

        // The accesses to the element at this position, and the usages of the whole tuple, which may hand off every element.
        List<ExpressionSyntax> ElementUsages(int position)
        {
            var usages = new List<ExpressionSyntax>();
            foreach (var usage in walker.Usages)
            {
                if (TryGetElement(usage, semanticModel, cancellationToken, out var element, out var elementPosition))
                {
                    if (elementPosition == position)
                    {
                        usages.Add(element);
                    }
                }
                else
                {
                    usages.Add(usage);
                }
            }

            return usages;
        }

        bool ShouldNotDisposeElement(ExpressionSyntax usage, Recursion current)
        {
            return usage is IdentifierNameSyntax tuple
                ? HandsOffTuple(tuple, declarator, current)
                : ShouldNotDispose(usage, current);
        }
    }

    // The positions of the elements created by a tuple literal, Tuple.Create(...) or new Tuple<...>(...), or by a method, a property or an awaited task that returns a tuple.
    internal static List<int> CreatedElementPositions(ExpressionSyntax value, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        var positions = new List<int>();
        if (TupleElementArguments(value, semanticModel, cancellationToken) is { } arguments)
        {
            for (var i = 0; i < arguments.Count; i++)
            {
                if (IsCreation(arguments[i].Expression, semanticModel, cancellationToken))
                {
                    positions.Add(i);
                }
            }
        }
        else if (semanticModel.GetType(value, cancellationToken) is INamedTypeSymbol tupleType &&
                 IsTupleMember(tupleType))
        {
            var count = TupleElementCount(tupleType);
            for (var position = 0; position < count; position++)
            {
                using var recursive = RecursiveValues.Borrow(ReturnedTupleElementValues(value, count, position, semanticModel, cancellationToken, out var isCreatedBySignature), semanticModel, cancellationToken);
                if (isCreatedBySignature ||
                    IsAnyCreation(recursive, semanticModel, cancellationToken))
                {
                    positions.Add(position);
                }
            }
        }

        return positions;
    }

    // The element read by pair.ItemN or by a named element such as pair.Reader, and its position. A nullable tuple is read through pair.Value.ItemN or pair.GetValueOrDefault().ItemN.
    internal static bool TryGetElement(ExpressionSyntax usage, SemanticModel semanticModel, CancellationToken cancellationToken, [NotNullWhen(true)] out MemberAccessExpressionSyntax? element, out int position)
    {
        usage = TupleValue(usage, semanticModel, cancellationToken);
        if (usage.Parent is MemberAccessExpressionSyntax { RawKind: (int)SyntaxKind.SimpleMemberAccessExpression } memberAccess &&
            memberAccess.Expression == usage &&
            semanticModel.GetSymbolSafe(memberAccess.Name, cancellationToken) is { } member)
        {
            var name = member switch
            {
                IFieldSymbol { ContainingType.IsTupleType: true } field
                    => (field.CorrespondingTupleField ?? field).Name,
                IPropertySymbol { ContainingType: { } containingType } property
                    when IsSystemTuple(containingType)
                    => property.Name,
                _ => null,
            };

            if (name is { } &&
                name.StartsWith("Item", StringComparison.Ordinal) &&
                int.TryParse(name.Substring(4), NumberStyles.None, CultureInfo.InvariantCulture, out var number))
            {
                element = memberAccess;
                position = number - 1;
                return true;
            }
        }

        element = null;
        position = -1;
        return false;
    }

    // The expression that holds the value of the tuple read by this usage: the usage itself, or pair!, (pair) and, for a nullable tuple, pair.Value or pair.GetValueOrDefault().
    private static ExpressionSyntax TupleValue(ExpressionSyntax usage, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        while (true)
        {
            switch (usage.Parent)
            {
                case PostfixUnaryExpressionSyntax { RawKind: (int)SyntaxKind.SuppressNullableWarningExpression } suppressed:
                    usage = suppressed;
                    break;
                case ParenthesizedExpressionSyntax parenthesized:
                    usage = parenthesized;
                    break;
                case MemberAccessExpressionSyntax { RawKind: (int)SyntaxKind.SimpleMemberAccessExpression, Name.Identifier.ValueText: "Value" } valueAccess
                    when valueAccess.Expression == usage &&
                         semanticModel.GetSymbolSafe(valueAccess.Name, cancellationToken) is IPropertySymbol { ContainingType.OriginalDefinition.SpecialType: SpecialType.System_Nullable_T }:
                    usage = valueAccess;
                    break;
                case MemberAccessExpressionSyntax { RawKind: (int)SyntaxKind.SimpleMemberAccessExpression, Name.Identifier.ValueText: "GetValueOrDefault", Parent: InvocationExpressionSyntax { ArgumentList.Arguments.Count: 0 } invocation } methodAccess
                    when methodAccess.Expression == usage &&
                         semanticModel.GetSymbolSafe(methodAccess.Name, cancellationToken) is IMethodSymbol { ContainingType.OriginalDefinition.SpecialType: SpecialType.System_Nullable_T }:
                    usage = invocation;
                    break;
                default:
                    return usage;
            }
        }
    }

    // The values that a method, a local function, a property or an awaited task returns at this position of the tuple it returns: the element of each returned
    // tuple literal, Tuple.Create(...) or new Tuple<...>(...). A method without source, or an interface, abstract or extern method named as creating, has no values: isCreatedBySignature is true when its signature says that it creates the element.
    private static List<ExpressionSyntax> ReturnedTupleElementValues(ExpressionSyntax value, int count, int position, SemanticModel semanticModel, CancellationToken cancellationToken, out bool isCreatedBySignature)
    {
        var values = new List<ExpressionSyntax>();
        isCreatedBySignature = false;
        using var walker = ReturnValueWalker.Borrow(value, ReturnValueSearch.RecursiveInside, semanticModel, cancellationToken);
        foreach (var returned in walker.Values)
        {
            if (TupleElementArguments(returned, semanticModel, cancellationToken) is { } arguments)
            {
                if (arguments.Count == count)
                {
                    values.Add(arguments[position].Expression);
                }
            }
            else if (returned is InvocationExpressionSyntax &&
                     semanticModel.GetSymbolSafe(returned, cancellationToken) is IMethodSymbol method &&
                     (method.DeclaringSyntaxReferences.IsEmpty || IsFactoryWithoutBody(method)))
            {
                isCreatedBySignature |= IsMethodCreatingTupleElement(method, count, position, semanticModel.Compilation);
            }
        }

        return values;
    }

    // The elements of a tuple literal, of Tuple.Create(...) or of new Tuple<...>(...).
    private static SeparatedSyntaxList<ArgumentSyntax>? TupleElementArguments(ExpressionSyntax value, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        while (value is ParenthesizedExpressionSyntax { Expression: { } inner })
        {
            value = inner;
        }

        var arguments = value switch
        {
            TupleExpressionSyntax tupleExpression
                => tupleExpression.Arguments,
            InvocationExpressionSyntax { ArgumentList.Arguments: { } invocationArguments } invocation
                when invocation.IsSymbol(KnownSymbols.Tuple.Create, semanticModel, cancellationToken) ||
                     invocation.IsSymbol(KnownSymbols.ValueTuple.Create, semanticModel, cancellationToken)
                => invocationArguments,
            BaseObjectCreationExpressionSyntax { ArgumentList.Arguments: { } creationArguments } objectCreation
                when IsSystemTuple(semanticModel.GetType(objectCreation, cancellationToken))
                => creationArguments,
            _ => (SeparatedSyntaxList<ArgumentSyntax>?)null,
        };

        // A System.Tuple keeps its eighth element and those after it in Rest, which is not followed.
        if (arguments is { Count: > 7 } &&
            value is not TupleExpressionSyntax)
        {
            return null;
        }

        return arguments;
    }

    private static bool IsSystemTuple(ITypeSymbol? type)
    {
        return type is INamedTypeSymbol { ContainingNamespace: { MetadataName: "System", ContainingNamespace.IsGlobalNamespace: true } } namedType &&
               namedType.MetadataName.StartsWith("Tuple`", StringComparison.Ordinal);
    }

    // Returning, passing, assigning, storing, deconstructing or capturing the whole tuple hands off every element.
    private static bool HandsOffTuple(IdentifierNameSyntax usage, VariableDeclaratorSyntax declarator, Recursion recursion)
    {
        var value = TupleValue(usage, recursion.SemanticModel, recursion.CancellationToken);
        switch (value.Parent)
        {
            case ArgumentSyntax:
            case InitializerExpressionSyntax:
            case CollectionElementSyntax:
            case EqualsValueClauseSyntax:
            case AssignmentExpressionSyntax { Right: { } right }
                when right == value:
                return true;
        }

        if (IsMatchedWithDesignation(value))
        {
            return true;
        }

        if (usage.FirstAncestor<AnonymousFunctionExpressionSyntax>() is { } lambda &&
            !lambda.Contains(declarator))
        {
            return true;
        }

        if (usage.FirstAncestor<LocalFunctionStatementSyntax>() is { } localFunction &&
            !localFunction.Contains(declarator))
        {
            return true;
        }

        return ShouldNotDispose(usage, recursion);
    }

    // Matching the tuple against a pattern that declares a variable, such as pair is (var stream, _), deconstructs it like var (stream, _) = pair.
    private static bool IsMatchedWithDesignation(ExpressionSyntax usage)
    {
        return usage.Parent switch
        {
            IsPatternExpressionSyntax { Expression: { } expression, Pattern: { } pattern }
                when expression == usage
                => HasDesignation(pattern),
            SwitchExpressionSyntax { GoverningExpression: { } expression, Arms: { } arms }
                when expression == usage
                => arms.Any(x => HasDesignation(x.Pattern)),
            SwitchStatementSyntax { Expression: { } expression, Sections: { } sections }
                when expression == usage
                => sections.Any(x => x.Labels.Any(label => label is CasePatternSwitchLabelSyntax { Pattern: { } pattern } && HasDesignation(pattern))),
            _ => false,
        };

        static bool HasDesignation(PatternSyntax pattern)
        {
            return pattern.DescendantNodesAndSelf().Any(x => x is SingleVariableDesignationSyntax);
        }
    }
}
