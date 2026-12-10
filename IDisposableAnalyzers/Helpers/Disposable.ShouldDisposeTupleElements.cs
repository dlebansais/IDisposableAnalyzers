namespace IDisposableAnalyzers;

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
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
        if (declarator.Initializer is not { Value: { } value } ||
            TupleArguments(value, semanticModel, cancellationToken) is not { } arguments ||
            !semanticModel.TryGetSymbol(declarator, cancellationToken, out ILocalSymbol? local) ||
            !local.TryGetScope(cancellationToken, out var walkScope))
        {
            return false;
        }

        using var recursion = Recursion.Borrow(local.ContainingType, semanticModel, cancellationToken);
        using var walker = UsagesWalker.Borrow(local, walkScope, semanticModel, cancellationToken);
        var scope = LocalScope(declarator);
        for (var i = 0; i < arguments.Count; i++)
        {
            if (IsCreation(arguments[i].Expression, semanticModel, cancellationToken) &&
                ShouldDispose(ElementUsages(i), () => scope, local.Name, ShouldNotDisposeElement, recursion))
            {
                return true;
            }
        }

        return false;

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

    // The elements of a tuple literal, of Tuple.Create(...) or of new Tuple<...>(...), when one of them is a creation.
    private static SeparatedSyntaxList<ArgumentSyntax>? TupleArguments(ExpressionSyntax value, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        if (TupleElementArguments(value, semanticModel, cancellationToken) is { } candidates)
        {
            foreach (var argument in candidates)
            {
                if (IsCreation(argument.Expression, semanticModel, cancellationToken))
                {
                    return candidates;
                }
            }
        }

        return null;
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
                when invocation.IsSymbol(KnownSymbols.Tuple.Create, semanticModel, cancellationToken)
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

    // The element read by pair.ItemN or by a named element such as pair.Reader, and its position.
    private static bool TryGetElement(ExpressionSyntax usage, SemanticModel semanticModel, CancellationToken cancellationToken, [NotNullWhen(true)] out MemberAccessExpressionSyntax? element, out int position)
    {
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

    private static bool IsSystemTuple(ITypeSymbol? type)
    {
        return type is INamedTypeSymbol { ContainingNamespace: { MetadataName: "System", ContainingNamespace.IsGlobalNamespace: true } } namedType &&
               namedType.MetadataName.StartsWith("Tuple`", StringComparison.Ordinal);
    }

    // Returning, passing, assigning, storing, deconstructing or capturing the whole tuple hands off every element.
    private static bool HandsOffTuple(IdentifierNameSyntax usage, VariableDeclaratorSyntax declarator, Recursion recursion)
    {
        switch (usage.Parent)
        {
            case ArgumentSyntax:
            case InitializerExpressionSyntax:
            case CollectionElementSyntax:
            case EqualsValueClauseSyntax:
            case AssignmentExpressionSyntax { Right: { } right }
                when right == usage:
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
}
