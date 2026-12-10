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
    // The tuple and the position of the element assigned by pair.Item1 = value, pair.Reader = value or this.pair.Item1 = value.
    // Only the elements of a value tuple are fields that can be assigned, those of a System.Tuple are read-only properties.
    internal static bool TryGetAssignedTupleElement(ExpressionSyntax left, SemanticModel semanticModel, CancellationToken cancellationToken, [NotNullWhen(true)] out ExpressionSyntax? tuple, out int position)
    {
        if (left is MemberAccessExpressionSyntax { Expression: IdentifierNameSyntax or MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax } } memberAccess &&
            semanticModel.GetType(memberAccess.Expression, cancellationToken) is INamedTypeSymbol { IsTupleType: true } &&
            TryGetElement(memberAccess.Expression, semanticModel, cancellationToken, out var element, out position) &&
            element == left)
        {
            tuple = memberAccess.Expression;
            return true;
        }

        tuple = null;
        position = -1;
        return false;
    }

    // True when the element at this position held a created value before the assignment: from the initializer of a local, or from an earlier assignment of a creation to the element.
    // For a member, from the values the type assigns to the whole tuple, or, in a constructor, from the initializer of the member.
    internal static bool IsTupleElementAssignedWithCreated(ExpressionSyntax tuple, int position, AssignmentExpressionSyntax assignment, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        switch (semanticModel.GetSymbolSafe(tuple, cancellationToken))
        {
            case ILocalSymbol local:
                return (local.TrySingleDeclaration(cancellationToken, out var declaration) &&
                        declaration is VariableDeclaratorSyntax { Initializer.Value: { } value } &&
                        CreatedElementPositions(value, semanticModel, cancellationToken).Contains(position)) ||
                       IsElementCreatedBefore();
            case { } symbol
                when FieldOrProperty.TryCreate(symbol, out var member):
                if (assignment.FirstAncestor<ConstructorDeclarationSyntax>() is { })
                {
                    return (member.Initializer(cancellationToken) is { Value: { } initializer } &&
                            CreatedElementPositions(initializer, semanticModel, cancellationToken).Contains(position)) ||
                           IsElementCreatedBefore();
                }

                return CreatedTupleElements(member, semanticModel, cancellationToken, out _).Contains(position) &&
                       !IsTupleElementAssignedWithInjected(member, position, semanticModel, cancellationToken);
            default:
                return false;
        }

        bool IsElementCreatedBefore()
        {
            foreach (var other in ElementCreations(tuple, position, assignment, semanticModel, cancellationToken))
            {
                if (other.IsExecutedBefore(assignment) == ExecutedBefore.Yes)
                {
                    return true;
                }
            }

            return false;
        }
    }

    // True when pair.Item1.Dispose(), pair.Item1?.Dispose() or a cast of the element disposes the element before the assignment, and no creation is assigned to it in between.
    internal static bool IsTupleElementDisposedBefore(ExpressionSyntax tuple, int position, AssignmentExpressionSyntax assignment, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        if (FunctionScope(assignment) is not { } scope)
        {
            return false;
        }

        List<AssignmentExpressionSyntax>? creationsBefore = null;
        using var walker = InvocationWalker.Borrow(scope);

        // The nearest dispose is visited first, and the creations assigned before the assignment are collected once, a long sequence of dispose and reassign steps would take a time cubic in its length otherwise.
        for (var i = walker.Invocations.Count - 1; i >= 0; i--)
        {
            var invocation = walker.Invocations[i];
            if (invocation.IsExecutedBefore(assignment) != ExecutedBefore.No &&
                DisposeCall.MatchAny(invocation, semanticModel, cancellationToken) is { } dispose &&
                dispose.FindDisposed(semanticModel, cancellationToken) is IdentifierNameSyntax { Parent: MemberAccessExpressionSyntax disposed } name &&
                disposed.Name == name &&
                IsSameElement(disposed, tuple, position, semanticModel, cancellationToken) &&
                !IsReassignedAfter(invocation))
            {
                return true;
            }
        }

        return false;

        bool IsReassignedAfter(InvocationExpressionSyntax disposeInvocation)
        {
            creationsBefore ??= ElementCreations(tuple, position, assignment, semanticModel, cancellationToken).FindAll(x => x.IsExecutedBefore(assignment) == ExecutedBefore.Yes);
            foreach (var other in creationsBefore)
            {
                if (disposeInvocation.IsExecutedBefore(other) == ExecutedBefore.Yes)
                {
                    return true;
                }
            }

            return false;
        }
    }

    // The other assignments of a creation to the same element, in the method, accessor, local function or lambda of the assignment.
    private static List<AssignmentExpressionSyntax> ElementCreations(ExpressionSyntax tuple, int position, AssignmentExpressionSyntax assignment, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        if (FunctionScope(assignment) is not { } scope)
        {
            return new List<AssignmentExpressionSyntax>();
        }

        return scope.DescendantNodes()
                    .OfType<AssignmentExpressionSyntax>()
                    .Where(x => x != assignment &&
                                x.IsKind(SyntaxKind.SimpleAssignmentExpression) &&
                                x.Left is MemberAccessExpressionSyntax left &&
                                IsSameElement(left, tuple, position, semanticModel, cancellationToken) &&
                                IsCreation(x.Right, semanticModel, cancellationToken))
                    .ToList();
    }

    private static SyntaxNode? FunctionScope(SyntaxNode node)
    {
        return node.Ancestors().FirstOrDefault(x => x is AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax or AccessorDeclarationSyntax or BaseMethodDeclarationSyntax or CompilationUnitSyntax);
    }

    // True when the member access reads the element at this position of the same local or member, through pair.Item1, pair.Reader or this.pair.Item1.
    private static bool IsSameElement(MemberAccessExpressionSyntax candidate, ExpressionSyntax tuple, int position, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        return candidate.Expression is IdentifierNameSyntax or MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax } &&
               TryGetElement(candidate.Expression, semanticModel, cancellationToken, out var element, out var candidatePosition) &&
               element == candidate &&
               candidatePosition == position &&
               semanticModel.GetSymbolSafe(candidate.Expression, cancellationToken) is { } candidateSymbol &&
               semanticModel.GetSymbolSafe(tuple, cancellationToken) is { } tupleSymbol &&
               SymbolComparer.Equal(candidateSymbol, tupleSymbol);
    }
}
