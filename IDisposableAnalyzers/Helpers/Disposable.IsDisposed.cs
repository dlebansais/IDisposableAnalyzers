namespace IDisposableAnalyzers;

using System.Linq;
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

                if (IsDisposedByInstanceMethod(invocation))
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

        bool IsDisposedByInstanceMethod(InvocationExpressionSyntax invocation)
        {
            // A method of the same instance, such as Close() or Reset(), that disposes the member and does not assign it a new created value.
            if (symbol is not (IFieldSymbol { IsStatic: false } or IPropertySymbol { IsStatic: false }) ||
                invocation.Expression is not (IdentifierNameSyntax or MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax or BaseExpressionSyntax }) ||
                semanticModel.GetSymbolSafe(invocation, cancellationToken) is not IMethodSymbol { IsStatic: false } method ||
                !method.TrySingleDeclaration(cancellationToken, out MethodDeclarationSyntax? declaration))
            {
                return false;
            }

            using var disposeWalker = DisposeWalker.Borrow(declaration, semanticModel, cancellationToken);
            if (!disposeWalker.Invocations.Any(x => x.IsDisposing(symbol, semanticModel, cancellationToken)))
            {
                return false;
            }

            using var assignmentWalker = AssignmentExecutionWalker.For(symbol, declaration, SearchScope.Instance, semanticModel, cancellationToken);
            return !assignmentWalker.Assignments.Any(x => IsCreation(x.Right, semanticModel, cancellationToken));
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
