namespace IDisposableAnalyzers;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

using Gu.Roslyn.AnalyzerExtensions;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

internal static partial class Disposable
{
    // The creation is the assignment or the argument that gives the local or parameter its value, or null when it is the declaration of the local.
    internal static bool ShouldDispose(LocalOrParameter localOrParameter, SyntaxNode? creation, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        if (localOrParameter.Symbol is IParameterSymbol { RefKind: not RefKind.None })
        {
            return false;
        }

        if (localOrParameter.Type.IsAssignableTo(KnownSymbols.Task, semanticModel.Compilation))
        {
            return false;
        }

        if (ScopeOf(localOrParameter, cancellationToken) is BlockSyntax localBlock && IsVariableDeclarationWithDisposeAsExtensionCall(localBlock, semanticModel, cancellationToken))
        {
            return false;
        }

        using var recursion = Recursion.Borrow(localOrParameter.Symbol.ContainingType, semanticModel, cancellationToken);
        using var walker = UsagesWalker.Borrow(localOrParameter, semanticModel, cancellationToken);
        IReadOnlyList<ExpressionSyntax> usages = creation is AssignmentExpressionSyntax assignment
            ? walker.Usages.Where(x => !IsPreviousValue(x, assignment)).ToArray()
            : walker.Usages;
        if (creation is AssignmentExpressionSyntax { RawKind: (int)SyntaxKind.CoalesceAssignmentExpression } coalesceAssignment)
        {
            return !IsCoalescedValueHandled(coalesceAssignment);
        }

        return ShouldDispose(usages, () => ScopeOf(localOrParameter, cancellationToken), localOrParameter.Name, creation, x => LocalMoves.For(semanticModel.Compilation).IsMovedToHandledLocal(x, recursion), recursion);

        // After x ??= value, the previous value can be one that something else owns, so it is normal to dispose x in one branch only.
        // The assignment is often the value that a lambda returns, as in () => cached ??= Create().
        bool IsCoalescedValueHandled(AssignmentExpressionSyntax coalesce)
        {
            return (Identity(coalesce, Restart(recursion)) ?? coalesce).Parent is LambdaExpressionSyntax ||
                   usages.Append(coalesce).Any(x => ShouldNotDispose(x, recursion) ||
                                                    LocalMoves.For(semanticModel.Compilation).IsMovedToHandledLocal(x, recursion));
        }

        // In the statement x = new Wrapper(x), the argument is the previous value of x, and the new value still has to be disposed.
        static bool IsPreviousValue(ExpressionSyntax usage, AssignmentExpressionSyntax assignment)
        {
            return assignment is { Parent: ExpressionStatementSyntax } &&
                   assignment.Right.Contains(usage) &&
                   !usage.Ancestors().TakeWhile(x => x != assignment).Any(x => x is AnonymousFunctionExpressionSyntax);
        }
    }

    private static SyntaxNode? ScopeOf(LocalOrParameter localOrParameter, CancellationToken cancellationToken)
    {
        return localOrParameter.Symbol switch
        {
            IParameterSymbol { ContainingSymbol.DeclaringSyntaxReferences: { Length: 1 } references }
                => references[0].GetSyntax(cancellationToken),
            ILocalSymbol { DeclaringSyntaxReferences: { Length: 1 } references }
                => LocalScope(references[0].GetSyntax(cancellationToken)),
            _ => throw new InvalidOperationException("Should never get here."),
        };
    }

    // As below, where a usage can also assign the instance to a local that handles it.
    private static bool ShouldDispose(IReadOnlyList<ExpressionSyntax> usages, Func<SyntaxNode?> scopeOf, string name, SyntaxNode? creation, Func<ExpressionSyntax, bool> isMovedToHandledLocal, Recursion recursion)
    {
        return ShouldDispose(usages, scopeOf, name, creation, ShouldNotDispose, recursion) &&
               (!usages.Any(isMovedToHandledLocal) ||
                ShouldDispose(usages, scopeOf, name, creation, (x, r) => ShouldNotDispose(x, r) || isMovedToHandledLocal(x), recursion));
    }

    // True when no usage disposes or hands off the instance. A usage in one branch of an if statement only counts when the other branch handles the instance too,
    // unless the instance is created before it in the same branch, or in the condition: the other branch has nothing to handle.
    private static bool ShouldDispose(IReadOnlyList<ExpressionSyntax> usages, Func<SyntaxNode?> scopeOf, string name, SyntaxNode? creation, Func<ExpressionSyntax, Recursion, bool> shouldNotDispose, Recursion recursion)
    {
        foreach (var usage in usages)
        {
            if (shouldNotDispose(usage, recursion))
            {
                // A usage in the condition of an if statement that always runs belongs to the branch that contains the if statement.
                SyntaxNode location = usage;
                while (scopeOf() is { } scope &&
                       location.FirstAncestor<IfStatementSyntax>() is { Statement: { } statement } ifStatement &&
                       scope.Contains(ifStatement))
                {
                    if (usage.Parent is IsPatternExpressionSyntax &&
                        ifStatement.Condition.Contains(usage))
                    {
                        return false;
                    }

                    if (IsCreatedBeforeInBranch(ifStatement, usage) ||
                        IsInBranchWhereCreated(ifStatement, creation, usage, name))
                    {
                        return false;
                    }

                    if (statement.Contains(usage))
                    {
                        if (IsNotNullCheck(ifStatement.Condition, name))
                        {
                            return false;
                        }

                        // check that other branch is handled.
                        foreach (var other in usages)
                        {
                            if (scope.Contains(other) &&
                                other.SpanStart > statement.Span.End &&
                                shouldNotDispose(other, recursion))
                            {
                                return false;
                            }
                        }

                        return true;
                    }

                    // check that other branch is handled.
                    foreach (var other in usages)
                    {
                        if (statement.Contains(other) &&
                            shouldNotDispose(other, recursion))
                        {
                            return false;
                        }
                    }

                    if (!ifStatement.Condition.Contains(usage))
                    {
                        return true;
                    }

                    if (IsHandledWhenSkippedOrRefused(ifStatement, usage))
                    {
                        return false;
                    }

                    if (!IsHandedOffAlways(usage, ifStatement.Condition, recursion))
                    {
                        return true;
                    }

                    location = ifStatement;
                }

                return false;
            }
        }

        return true;

        // In if (flag && TryStore(x)) { return; } x.Dispose(); the instance is disposed when the method is not called, and when it does not take the instance.
        bool IsHandledWhenSkippedOrRefused(IfStatementSyntax ifStatement, ExpressionSyntax usage)
        {
            return IsFalseWhenSkipped(usage, ifStatement.Condition, name) &&
                   usages.Any(x => x.SpanStart > ifStatement.Statement.Span.End &&
                                   shouldNotDispose(x, recursion));
        }

        bool IsCreatedBeforeInBranch(IfStatementSyntax ifStatement, ExpressionSyntax usage)
        {
            SyntaxNode? branch = ifStatement.Statement.Contains(usage) ? ifStatement.Statement : ifStatement.Else;
            return creation is { } &&
                   branch is { } &&
                   branch.Contains(usage) &&
                   branch.Contains(creation) &&
                   creation.Span.End < usage.SpanStart;
        }

        static bool IsNotNullCheck(ExpressionSyntax condition, string name)
        {
            return condition switch
            {
                BinaryExpressionSyntax { RawKind: (int)SyntaxKind.NotEqualsExpression, Left: IdentifierNameSyntax left, Right: LiteralExpressionSyntax { RawKind: (int)SyntaxKind.NullLiteralExpression } }
                    => left.Identifier.ValueText == name,
                BinaryExpressionSyntax { RawKind: (int)SyntaxKind.NotEqualsExpression, Left: LiteralExpressionSyntax { RawKind: (int)SyntaxKind.NullLiteralExpression }, Right: IdentifierNameSyntax right }
                    => right.Identifier.ValueText == name,
                IsPatternExpressionSyntax { Expression: IdentifierNameSyntax identifier, Pattern: UnaryPatternSyntax { Pattern: ConstantPatternSyntax { Expression: LiteralExpressionSyntax { RawKind: (int)SyntaxKind.NullLiteralExpression } } } }
                    => identifier.Identifier.ValueText == name,
                IsPatternExpressionSyntax { Expression: IdentifierNameSyntax identifier, Pattern: RecursivePatternSyntax { Designation: null, PositionalPatternClause: null, PropertyPatternClause.Subpatterns.Count: 0, Type: null } }
                    => identifier.Identifier.ValueText == name,
                _ => false,
            };
        }
    }

    // The scope where a local declared by this syntax is visible: its block, or the compilation unit for top-level statements.
    private static SyntaxNode? LocalScope(SyntaxNode declaration)
    {
        return (SyntaxNode?)declaration.FirstAncestor<BlockSyntax>() ??
               declaration.FirstAncestor<CompilationUnitSyntax>();
    }

    private static bool ShouldNotDispose(ExpressionSyntax usage, Recursion recursion)
    {
        if (Returns(usage, Restart(recursion)))
        {
            return true;
        }

        if (Assigns(usage, Restart(recursion), out _))
        {
            return true;
        }

        if (AssignsOutOrRefParameter(usage, Restart(recursion)))
        {
            return true;
        }

        if (Stores(usage, Restart(recursion), out _))
        {
            return true;
        }

        if (Disposes(usage, Restart(recursion)))
        {
            return true;
        }

        if (DisposedByReturnValue(usage, Restart(recursion), out _))
        {
            return true;
        }

        if (IsReceiverAcquiredByExtension(usage, recursion))
        {
            return true;
        }

        if (IsAcquiredByIndexer(usage, recursion))
        {
            return true;
        }

        return false;
    }

    // Assigning to an out or ref parameter hands the instance to the caller, like returning it.
    private static bool AssignsOutOrRefParameter(ExpressionSyntax candidate, Recursion recursion)
    {
        return candidate switch
        {
            { Parent: AssignmentExpressionSyntax { RawKind: (int)SyntaxKind.SimpleAssignmentExpression or (int)SyntaxKind.CoalesceAssignmentExpression, Left: { } left, Right: { } right } }
                => right.Contains(candidate) &&
                   recursion.SemanticModel.TryGetSymbol(left, recursion.CancellationToken, out var assignedSymbol) &&
                   assignedSymbol is IParameterSymbol { RefKind: RefKind.Out or RefKind.Ref },
            { }
                when Identity(candidate, recursion) is { } id
                => AssignsOutOrRefParameter(id, recursion),
            _ => false,
        };
    }

    // Each check follows the same calls, for example to a method that returns its receiver, and a recursion visits each call only once.
    private static Recursion Restart(Recursion recursion)
    {
        recursion.Restart(recursion.SemanticModel, recursion.CancellationToken);
        return recursion;
    }

    // For simplicity reasons, we do not validate the variable type, or what is to the left of the call.
    // Instead, we simply check if the last invocation of the rhs is `.DisposeWith(<one argument>);`, and not one that wraps the receiver.
    private static bool IsVariableDeclarationWithDisposeAsExtensionCall(BlockSyntax localBlock, SemanticModel semanticModel, CancellationToken cancellationToken)
        => localBlock is { Statements: { Count: 1 } statements } &&
           statements[0] is LocalDeclarationStatementSyntax { Declaration.Variables: { Count: 1 } vars } &&
           vars[0].Initializer is { Value: InvocationExpressionSyntax { ArgumentList.Arguments.Count: 1, Expression: MemberAccessExpressionSyntax { Name.Identifier.Value: "DisposeWith" } } invocation } &&
           !WrapsReceiver(invocation, semanticModel, cancellationToken);
}
