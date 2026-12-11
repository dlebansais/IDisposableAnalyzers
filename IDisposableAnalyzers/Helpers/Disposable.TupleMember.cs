namespace IDisposableAnalyzers;

using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Threading;

using Gu.Roslyn.AnalyzerExtensions;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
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
        var isAcquiring = member.Symbol is IPropertySymbol property &&
                          OwnershipTransfer.IsAcquiringStorage(property, semanticModel.Compilation);
        using var walker = AssignedValueWalker.Borrow(member.Symbol, semanticModel, cancellationToken);
        using var recursion = Recursion.Borrow(member.ContainingType, semanticModel, cancellationToken);
        for (var position = 0; position < count; position++)
        {
            // A tuple acquired as a whole can have elements that are not disposable.
            if (!IsPotentiallyAssignableFrom(TupleElementType(tupleType, position), semanticModel.Compilation))
            {
                continue;
            }

            using var recursive = RecursiveValues.Borrow(MemberElementValues(member, walker, count, position, semanticModel, cancellationToken, out var isCreatedBySignature), semanticModel, cancellationToken);
            if ((isAcquiring || isCreatedBySignature || IsAnyCreation(recursive, semanticModel, cancellationToken)) &&
                !IsStoredElsewhere(recursive))
            {
                created.Add(position);
                isMixed |= IsTupleElementCachedOrInjected(member, walker, count, position, semanticModel, cancellationToken);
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

    // True when the element at this position of a tuple member is assigned an injected or cached value, through the whole tuple or through the element.
    internal static bool IsTupleElementAssignedWithInjected(FieldOrProperty member, int position, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        if (member.Type is not INamedTypeSymbol tupleType ||
            !IsTupleMember(tupleType))
        {
            return false;
        }

        using var walker = AssignedValueWalker.Borrow(member.Symbol, semanticModel, cancellationToken);
        return IsTupleElementCachedOrInjected(member, walker, TupleElementCount(tupleType), position, semanticModel, cancellationToken);
    }

    // A tuple member that is not assigned as a whole, and whose elements are all assigned in the same SetUp, OneTimeSetUp, TestInitialize, ClassInitialize
    // or StartAsync method, as this.pair.Item1 = value, is handled like an ordinary member assigned in this method.
    internal static bool IsTupleElementAssignedInInitialize(FieldOrProperty member, SemanticModel semanticModel, CancellationToken cancellationToken, [NotNullWhen(true)] out MethodDeclarationSyntax? initialize)
    {
        initialize = null;
        using var walker = AssignedValueWalker.Borrow(member.Symbol, semanticModel, cancellationToken);
        if (walker.Values.Count > 0)
        {
            return false;
        }

        foreach (var assignment in ElementAssignments(member, -1, semanticModel, cancellationToken))
        {
            if (assignment.FirstAncestor<MethodDeclarationSyntax>() is not { } method ||
                (initialize is { } && initialize != method))
            {
                initialize = null;
                return false;
            }

            initialize = method;
        }

        if (initialize is { } &&
            InitializeAndCleanup.IsInitialize(initialize, semanticModel, cancellationToken))
        {
            return true;
        }

        initialize = null;
        return false;
    }

    // True when the element is assigned in a SetUp method, or another initialize method, and disposed in the matching TearDown method.
    internal static bool IsTupleElementAssignedInInitializeAndDisposed(ExpressionSyntax tuple, int position, AssignmentExpressionSyntax assignment, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        if (semanticModel.GetSymbolSafe(tuple, cancellationToken) is not { } symbol ||
            !FieldOrProperty.TryCreate(symbol, out var member) ||
            !IsTupleElementAssignedInInitialize(member, semanticModel, cancellationToken, out var initialize) ||
            !initialize.Contains(assignment) ||
            InitializeAndCleanup.FindCleanup(initialize, semanticModel, cancellationToken) is not { } cleanup)
        {
            return false;
        }

        using var walker = DisposeWalker.Borrow(cleanup, semanticModel, cancellationToken);
        return UndisposedTupleElements(member, new[] { position }, walker, semanticModel, cancellationToken).Count == 0;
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

    // An element of the member itself, as in this.pair = (this.pair.Item1, count) or this.pair.Item1 = this.pair.Item2, keeps or moves a value the member already holds:
    // it is not an injected value itself, but the values of the element it is read from are followed instead.
    private static bool IsTupleElementCachedOrInjected(FieldOrProperty member, AssignedValueWalker walker, int count, int position, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        var positions = new List<int> { position };
        var others = new List<ExpressionSyntax>();
        for (var i = 0; i < positions.Count; i++)
        {
            using var values = RecursiveValues.Borrow(MemberElementValues(member, walker, count, positions[i], semanticModel, cancellationToken, out _), semanticModel, cancellationToken);
            values.Reset();
            while (values.MoveNext())
            {
                if (IsOwnElement(values.Current, out var source))
                {
                    if (!positions.Contains(source))
                    {
                        positions.Add(source);
                    }
                }
                else
                {
                    others.Add(values.Current);
                }
            }
        }

        using var recursive = RecursiveValues.Borrow(others, semanticModel, cancellationToken);
        return IsAnyCachedOrInjected(recursive, semanticModel, cancellationToken);

        bool IsOwnElement(ExpressionSyntax value, out int source)
        {
            source = -1;
            return value is MemberAccessExpressionSyntax { Expression: IdentifierNameSyntax or MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax } } memberAccess &&
                   TryGetElement(memberAccess.Expression, semanticModel, cancellationToken, out var element, out source) &&
                   element == memberAccess &&
                   IsMemberOrCopy(memberAccess.Expression, new HashSet<ISymbol>(SymbolEqualityComparer.Default));
        }

        // The member itself, or a local whose assigned values are all the member or such a local, as p in var p = this.pair; this.pair = (p.Item1, count).
        bool IsMemberOrCopy(ExpressionSyntax expression, HashSet<ISymbol> visited)
        {
            switch (semanticModel.GetSymbolSafe(expression, cancellationToken))
            {
                case ILocalSymbol local when visited.Add(local):
                    using (var walker = AssignedValueWalker.Borrow(expression, semanticModel, cancellationToken))
                    {
                        return walker.Values.Count > 0 &&
                               walker.Values.All(x => IsMemberOrCopy(x, visited));
                    }

                case { } symbol:
                    return SymbolComparer.Equal(symbol.OriginalDefinition, member.Symbol);
                default:
                    return false;
            }
        }
    }

    // The values of the element at this position, and the values of the whole tuple that are not a tuple literal, Tuple.Create(...) or new Tuple<...>(...),
    // with the values they return at this position when they are the result of a method or a property, and the values assigned to the element itself.
    private static List<ExpressionSyntax> MemberElementValues(FieldOrProperty member, AssignedValueWalker walker, int count, int position, SemanticModel semanticModel, CancellationToken cancellationToken, out bool isCreatedBySignature)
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

        values.AddRange(AssignedElementValues(member, position, semanticModel, cancellationToken));
        return values;
    }

    // The values assigned to the element at this position by this.pair.Item1 = value, pair.Reader = value or this.pair.Item1 ??= value, in all the parts of the containing type.
    private static List<ExpressionSyntax> AssignedElementValues(FieldOrProperty member, int position, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        var values = new List<ExpressionSyntax>();
        foreach (var assignment in ElementAssignments(member, position, semanticModel, cancellationToken))
        {
            values.Add(AssignedElementValue(assignment, position, semanticModel, cancellationToken));
        }

        return values;
    }

    // this.pair.Item1 = this.pair.Item1 ?? value keeps the value the element already holds, which is not an injected value: only the other operand is assigned.
    private static ExpressionSyntax AssignedElementValue(AssignmentExpressionSyntax assignment, int position, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        var value = assignment.Right;
        while (value is ParenthesizedExpressionSyntax { Expression: { } inner })
        {
            value = inner;
        }

        if (value is BinaryExpressionSyntax { RawKind: (int)SyntaxKind.CoalesceExpression, Left: MemberAccessExpressionSyntax coalesced, Right: { } other } &&
            assignment.Left is MemberAccessExpressionSyntax { Expression: { } tuple } &&
            IsSameElement(coalesced, tuple, position, semanticModel, cancellationToken))
        {
            return other;
        }

        return assignment.Right;
    }

    // The assignments to the element at this position, or to any element when position is -1, in all the parts of the containing type.
    // Only the elements of a value tuple are fields that can be assigned.
    private static List<AssignmentExpressionSyntax> ElementAssignments(FieldOrProperty member, int position, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        var assignments = new List<AssignmentExpressionSyntax>();
        if (member.Type is not INamedTypeSymbol { IsTupleType: true })
        {
            return assignments;
        }

        foreach (var reference in member.ContainingType.DeclaringSyntaxReferences)
        {
            foreach (var assignment in reference.GetSyntax(cancellationToken).DescendantNodes().OfType<AssignmentExpressionSyntax>())
            {
                if ((assignment.IsKind(SyntaxKind.SimpleAssignmentExpression) || assignment.IsKind(SyntaxKind.CoalesceAssignmentExpression)) &&
                    TryGetAssignedTupleElement(assignment.Left, semanticModel, cancellationToken, out var tuple, out var assignedPosition) &&
                    (position == -1 || assignedPosition == position) &&
                    semanticModel.GetSymbolSafe(tuple, cancellationToken) is { } symbol &&
                    SymbolComparer.Equal(symbol.OriginalDefinition, member.Symbol))
                {
                    assignments.Add(assignment);
                }
            }
        }

        return assignments;
    }
}
