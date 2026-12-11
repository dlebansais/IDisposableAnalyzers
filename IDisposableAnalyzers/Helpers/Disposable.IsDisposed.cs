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

            // The nearest dispose is visited first, an earlier one is often followed by a reassignment that takes long to find in a long scope.
            for (var i = walker.Invocations.Count - 1; i >= 0; i--)
            {
                var invocation = walker.Invocations[i];
                if (invocation.IsExecutedBefore(expression) == ExecutedBefore.No ||
                    IsInNestedAnonymousFunction(invocation, block) ||
                    IsInTypeDeclarationNextToTopLevelStatements(invocation, block) ||
                    IsOutsideLocalFunctionOfExpression(invocation) ||
                    IsInLocalFunctionNotContainingExpression(invocation, block) ||
                    IsLocalRedeclaredInLoopBefore(invocation, block))
                {
                    continue;
                }

                if (DisposeCall.MatchAny(invocation, semanticModel, cancellationToken) is { } dispose &&
                    dispose.IsDisposing(symbol, semanticModel, cancellationToken) &&
                    !IsExchangedWithCreation(dispose) &&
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

        static SyntaxNode? Scope(SyntaxNode node)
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

            // Top-level statements have no enclosing block, they run in order in the compilation unit.
            return node.FirstAncestor<GlobalStatementSyntax>()?.Parent;
        }

        bool IsDisposedByInstanceMethod(InvocationExpressionSyntax invocation)
        {
            // A method of the same instance, such as Close() or Reset(), that disposes the member and does not assign it a new created value.
            // A captured parameter of a primary constructor is like a field, the methods of the instance do not see another parameter.
            if (symbol is not (IFieldSymbol { IsStatic: false } or IPropertySymbol { IsStatic: false } or IParameterSymbol) ||
                invocation.Expression is not (IdentifierNameSyntax or MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax or BaseExpressionSyntax }) ||
                semanticModel.GetSymbolSafe(invocation, cancellationToken) is not IMethodSymbol { IsStatic: false } method ||
                IsOverridable(invocation, method) ||
                !method.TrySingleDeclaration(cancellationToken, out MethodDeclarationSyntax? declaration))
            {
                return false;
            }

            using var disposeWalker = DisposeWalker.Borrow(declaration, semanticModel, cancellationToken);
            if (!disposeWalker.Invocations.Any(x => !IsInNestedAnonymousFunction(x.Invocation, declaration) &&
                                                    x.IsDisposing(symbol, semanticModel, cancellationToken)))
            {
                return false;
            }

            using var assignmentWalker = AssignmentExecutionWalker.For(symbol, declaration, SearchScope.Instance, semanticModel, cancellationToken);
            return !assignmentWalker.Assignments.Any(x => IsCreation(x.Right, semanticModel, cancellationToken));
        }

        bool IsOverridable(InvocationExpressionSyntax invocation, IMethodSymbol method)
        {
            // A virtual call may run an override that does not dispose the member, a call through base or in a sealed type runs the declared method.
            if (invocation.Expression is MemberAccessExpressionSyntax { Expression: BaseExpressionSyntax } ||
                !(method.IsVirtual || method.IsAbstract || (method.IsOverride && !method.IsSealed)))
            {
                return false;
            }

            return invocation.FirstAncestor<TypeDeclarationSyntax>() is not { } typeDeclaration ||
                   semanticModel.GetDeclaredSymbolSafe(typeDeclaration, cancellationToken) is not { IsSealed: true };
        }

        static bool IsInNestedAnonymousFunction(SyntaxNode node, SyntaxNode scope)
        {
            // A lambda inside the scope is not known to run before the expression.
            return node.FirstAncestor<AnonymousFunctionExpressionSyntax>() is { } lambda &&
                   scope.Contains(lambda);
        }

        static bool IsInTypeDeclarationNextToTopLevelStatements(SyntaxNode node, SyntaxNode scope)
        {
            // The compilation unit is the scope of top-level statements, the types declared next to them do not run with them.
            return scope is CompilationUnitSyntax &&
                   node.FirstAncestor<GlobalStatementSyntax>() is null;
        }

        bool IsOutsideLocalFunctionOfExpression(SyntaxNode node)
        {
            // A local function can be called from anywhere in its scope, a statement before its declaration is not known to run before its body.
            return expression.FirstAncestor<LocalFunctionStatementSyntax>() is { } localFunction &&
                   !localFunction.Contains(node);
        }

        bool IsInLocalFunctionNotContainingExpression(SyntaxNode node, SyntaxNode scope)
        {
            // The body of a local function only runs when it is called, its declaration is not known to run before the expression.
            return node.FirstAncestor<LocalFunctionStatementSyntax>() is { } localFunction &&
                   scope.Contains(localFunction) &&
                   !localFunction.Contains(expression);
        }

        bool IsLocalRedeclaredInLoopBefore(InvocationExpressionSyntax invocation, SyntaxNode scope)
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

        bool IsExchangedWithCreation(DisposeCall disposeCall)
        {
            // Interlocked.Exchange(ref x, new T())?.Dispose() disposes the previous value of x, x then holds the created value.
            return disposeCall.FindExchangedValue(semanticModel, cancellationToken) is { } value &&
                   IsCreation(value, semanticModel, cancellationToken);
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
