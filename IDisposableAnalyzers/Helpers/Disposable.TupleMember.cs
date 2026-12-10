namespace IDisposableAnalyzers;

using System.Collections.Generic;
using System.Threading;

using Gu.Roslyn.AnalyzerExtensions;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

internal static partial class Disposable
{
    // A field or property of a tuple type is followed element by element, like a tuple local. A System.Tuple with more than seven elements keeps the others in Rest, which is not followed.
    internal static bool IsTupleMember(ITypeSymbol type)
    {
        return type is INamedTypeSymbol { IsTupleType: true } ||
               (IsSystemTuple(type) && type is INamedTypeSymbol { Arity: < 8 });
    }

    internal static int TupleElementCount(INamedTypeSymbol tupleType)
    {
        return tupleType.IsTupleType
            ? tupleType.TupleElements.Length
            : tupleType.Arity;
    }

    internal static ITypeSymbol TupleElementType(INamedTypeSymbol tupleType, int position)
    {
        return tupleType.IsTupleType
            ? tupleType.TupleElements[position].Type
            : tupleType.TypeArguments[position];
    }

    // The name used to access the element: its name if the tuple has names, otherwise ItemN.
    internal static string TupleElementName(INamedTypeSymbol tupleType, int position)
    {
        return tupleType.IsTupleType
            ? tupleType.TupleElements[position].Name
            : $"Item{position + 1}";
    }

    // The positions of the elements of a tuple member that are assigned a created disposable that is not stored elsewhere.
    // isMixed is true when one of these elements is also assigned an injected or cached value.
    internal static IReadOnlyList<int> CreatedTupleElements(FieldOrProperty member, SemanticModel semanticModel, CancellationToken cancellationToken, out bool isMixed)
    {
        var created = new List<int>();
        isMixed = false;
        if (member.Type is not INamedTypeSymbol tupleType ||
            !IsTupleMember(tupleType))
        {
            return created;
        }

        var count = TupleElementCount(tupleType);
        using var walker = AssignedValueWalker.Borrow(member.Symbol, semanticModel, cancellationToken);
        using var recursion = Recursion.Borrow(member.ContainingType, semanticModel, cancellationToken);
        for (var position = 0; position < count; position++)
        {
            using var recursive = RecursiveValues.Borrow(MemberElementValues(walker, count, position, semanticModel, cancellationToken, out var isCreatedBySignature), semanticModel, cancellationToken);
            if ((isCreatedBySignature || IsAnyCreation(recursive, semanticModel, cancellationToken)) &&
                !IsStoredElsewhere(recursive))
            {
                created.Add(position);
                isMixed |= IsAnyCachedOrInjected(recursive, semanticModel, cancellationToken);
            }
        }

        return created;

        // A created element is stored in the member itself, through the tuple, which does not count.
        bool IsStoredElsewhere(RecursiveValues values)
        {
            values.Reset();
            while (values.MoveNext())
            {
                if (Stores(values.Current, recursion, out var container) &&
                    !BackingField.MemberOf(container).IsEquivalentTo(BackingField.MemberOf(member.Symbol)))
                {
                    return true;
                }
            }

            return false;
        }
    }

    // True when the element at this position of a tuple member is assigned an injected or cached value, through the whole tuple.
    internal static bool IsTupleElementAssignedWithInjected(FieldOrProperty member, int position, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        if (member.Type is not INamedTypeSymbol tupleType ||
            !IsTupleMember(tupleType))
        {
            return false;
        }

        using var walker = AssignedValueWalker.Borrow(member.Symbol, semanticModel, cancellationToken);
        using var recursive = RecursiveValues.Borrow(MemberElementValues(walker, TupleElementCount(tupleType), position, semanticModel, cancellationToken, out _), semanticModel, cancellationToken);
        return IsAnyCachedOrInjected(recursive, semanticModel, cancellationToken);
    }

    // True when every created element implements IAsyncDisposable but not IDisposable.
    internal static bool AreTupleElementsAsyncOnly(FieldOrProperty member, IReadOnlyList<int> positions, Compilation compilation)
    {
        if (member.Type is not INamedTypeSymbol tupleType ||
            positions.Count == 0)
        {
            return false;
        }

        foreach (var position in positions)
        {
            if (!IsTupleElementAsyncOnly(tupleType, position, compilation))
            {
                return false;
            }
        }

        return true;
    }

    internal static bool IsTupleElementAsyncOnly(INamedTypeSymbol tupleType, int position, Compilation compilation)
    {
        var type = TupleElementType(tupleType, position);
        return IsAssignableFrom(type, compilation) &&
               IsAsyncOnly(type, compilation);
    }

    // The positions that are not disposed by the code the walker visited: an access to the element, such as this.pair.Item1.Dispose(), counts for this element,
    // and a use of the whole tuple, such as passing it to a method, counts for every element, as a use of an ordinary member does.
    internal static List<int> UndisposedTupleElements(FieldOrProperty member, IReadOnlyList<int> positions, DisposeWalker walker, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        var undisposed = new List<int>(positions);
        foreach (var identifier in walker.Identifiers)
        {
            if (identifier.Identifier.ValueText == member.Name &&
                semanticModel.TryGetSymbol(identifier, cancellationToken, out var symbol) &&
                SymbolComparer.Equal(symbol.OriginalDefinition, member.Symbol))
            {
                if (TryGetElement(WithThis(identifier), semanticModel, cancellationToken, out _, out var position))
                {
                    _ = undisposed.Remove(position);
                }
                else
                {
                    undisposed.Clear();
                }
            }
        }

        return undisposed;

        // this.pair, of which the element is accessed as this.pair.Item1.
        static ExpressionSyntax WithThis(IdentifierNameSyntax identifier)
        {
            if (identifier.Parent is MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax } memberAccess &&
                memberAccess.Name == identifier)
            {
                return memberAccess;
            }

            return identifier;
        }
    }

    // The values of the element at this position, and the values of the whole tuple that are not a tuple literal, Tuple.Create(...) or new Tuple<...>(...),
    // with the values they return at this position when they are the result of a method or a property.
    private static List<ExpressionSyntax> MemberElementValues(AssignedValueWalker walker, int count, int position, SemanticModel semanticModel, CancellationToken cancellationToken, out bool isCreatedBySignature)
    {
        var values = new List<ExpressionSyntax>();
        isCreatedBySignature = false;
        foreach (var value in walker.Values)
        {
            if (TupleElementArguments(value, semanticModel, cancellationToken) is { } arguments &&
                arguments.Count == count)
            {
                values.Add(arguments[position].Expression);
            }
            else
            {
                values.Add(value);
                values.AddRange(ReturnedTupleElementValues(value, count, position, semanticModel, cancellationToken, out var isCreated));
                isCreatedBySignature |= isCreated;
            }
        }

        return values;
    }
}
