namespace IDisposableAnalyzers;

using System.Threading;

using Gu.Roslyn.AnalyzerExtensions;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

internal static partial class Disposable
{
    internal static bool IsDisposedBefore(ISymbol symbol, ExpressionSyntax expression, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        if (Scope(expression) is { } block)
        {
            using var walker = InvocationWalker.Borrow(block);
            foreach (var invocation in walker.Invocations)
            {
                if (invocation.IsExecutedBefore(expression) == ExecutedBefore.No ||
                    IsInNestedAnonymousFunction(invocation, block) ||
                    IsLocalRedeclaredInLoopBefore(invocation, block))
                {
                    continue;
                }

                if (DisposeCall.MatchAny(invocation, semanticModel, cancellationToken) is { } dispose &&
                    dispose.IsDisposing(symbol, semanticModel, cancellationToken) &&
                    !IsReassignedAfter(block, dispose))
                {
                    return true;
                }
            }
        }

        if (expression is AssignmentExpressionSyntax { Left: { } left } &&
            semanticModel.GetSymbolSafe(left, cancellationToken) is IPropertySymbol property &&
            property.TryGetSetter(cancellationToken, out var setter))
        {
            using var pooled = InvocationWalker.Borrow(setter);
            foreach (var invocation in pooled.Invocations)
            {
                if (DisposeCall.MatchAny(invocation, semanticModel, cancellationToken) is { } dispose &&
                    (dispose.IsDisposing(symbol, semanticModel, cancellationToken) ||
                     dispose.IsDisposing(property, semanticModel, cancellationToken)) &&
                    !IsReassignedAfter(setter, dispose))
                {
                    return true;
                }
            }
        }

        return false;

        static BlockSyntax? Scope(SyntaxNode node)
        {
            if (node.FirstAncestor<AnonymousFunctionExpressionSyntax>() is { Body: BlockSyntax lambdaBody })
            {
                return lambdaBody;
            }

            if (node.FirstAncestor<AccessorDeclarationSyntax>() is { Body: { } accessorBody })
            {
                return accessorBody;
            }

            if (node.FirstAncestor<BaseMethodDeclarationSyntax>() is { Body: { } methodBody })
            {
                return methodBody;
            }

            return null;
        }

        static bool IsInNestedAnonymousFunction(SyntaxNode node, BlockSyntax scope)
        {
            // A lambda inside the scope is not known to run before the expression.
            return node.FirstAncestor<AnonymousFunctionExpressionSyntax>() is { } lambda &&
                   scope.Contains(lambda);
        }

        bool IsLocalRedeclaredInLoopBefore(InvocationExpressionSyntax invocation, BlockSyntax scope)
        {
            // A dispose after the expression only runs before it through the back edge of a loop.
            // When the local is declared inside the body of that loop, the back edge declares a new instance.
            // An assignment is about the previous value of the local, which this does not apply to.
            if (symbol is not ILocalSymbol ||
                expression is AssignmentExpressionSyntax ||
                invocation.SpanStart < expression.SpanStart ||
                symbol.DeclaringSyntaxReferences.Length != 1)
            {
                return false;
            }

            var declaration = symbol.DeclaringSyntaxReferences[0].GetSyntax(cancellationToken);
            foreach (var ancestor in expression.Ancestors())
            {
                if (ReferenceEquals(ancestor, scope))
                {
                    return false;
                }

                if (LoopBody(ancestor) is { } body)
                {
                    return body.Contains(invocation) &&
                           body.Contains(declaration);
                }
            }

            return false;

            static StatementSyntax? LoopBody(SyntaxNode node)
            {
                return node switch
                {
                    WhileStatementSyntax { Statement: { } statement } => statement,
                    DoStatementSyntax { Statement: { } statement } => statement,
                    ForStatementSyntax { Statement: { } statement } => statement,
                    CommonForEachStatementSyntax { Statement: { } statement } => statement,
                    _ => null,
                };
            }
        }

        bool IsReassignedAfter(SyntaxNode scope, DisposeCall disposeCall)
        {
            using var walker = AssignmentWalker.Borrow(scope);
            foreach (var assignment in walker.Assignments)
            {
                if (assignment.TryFirstAncestor(out StatementSyntax? statement) &&
                    disposeCall.Invocation.IsExecutedBefore(statement) == ExecutedBefore.Yes &&
                    IsExecutedBefore(statement) &&
                    semanticModel.TryGetSymbol(assignment.Left, cancellationToken, out var assigned) &&
                    SymbolComparer.Equal(assigned, symbol) &&
                    IsCreation(assignment.Right, semanticModel, cancellationToken))
                {
                    return true;
                }
            }

            return false;

            bool IsExecutedBefore(StatementSyntax assignStatement)
            {
                return assignStatement.IsExecutedBefore(expression) switch
                {
                    ExecutedBefore.Yes => true,
                    ExecutedBefore.No => false,
                    _ => WhenMaybe(),
                };

                bool WhenMaybe()
                {
                    if (assignStatement.Contains(expression))
                    {
                        return false;
                    }

                    if (disposeCall.Invocation.FirstAncestor<ExpressionStatementSyntax>() is { } disposeStatement &&
                        assignStatement.Parent == disposeStatement.Parent)
                    {
                        return true;
                    }

                    return false;
                }
            }
        }
    }
}
