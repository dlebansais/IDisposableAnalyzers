namespace IDisposableAnalyzers;

using System.Linq;
using System.Threading;

using Gu.Roslyn.AnalyzerExtensions;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

internal static partial class Disposable
{
    internal static bool IsDisposedBefore(ISymbol symbol, ExpressionSyntax expression, SemanticModel semanticModel, CancellationToken cancellationToken, RefArgumentEffects? refArgumentEffects = null)
    {
        refArgumentEffects ??= new RefArgumentEffects();
        if (Scope(expression) is { } block)
        {
            using var walker = InvocationWalker.Borrow(block);
            var isAssignedByRef = false;

            // The nearest dispose is visited first, an earlier one is often followed by a reassignment that takes long to find in a long scope.
            for (var i = walker.Invocations.Count - 1; i >= 0; i--)
            {
                var invocation = walker.Invocations[i];
                if (!IsKnownToRunBefore(invocation, block))
                {
                    continue;
                }

                if (DisposeCall.MatchAny(invocation, semanticModel, cancellationToken) is { } dispose &&
                    dispose.IsDisposing(symbol, semanticModel, cancellationToken) &&
                    !IsExchangedWithCreation(dispose) &&
                    !IsReassignedAfter(block, invocation))
                {
                    return true;
                }

                if (IsDisposedByHelper(invocation) &&
                    !IsReassignedAfter(block, invocation))
                {
                    return true;
                }

                if (!isAssignedByRef &&
                    IsAssigning() &&
                    FindRefEffect(invocation) is { } effect)
                {
                    if (effect.IsReleased &&
                        !IsReassignedAfter(block, invocation))
                    {
                        return true;
                    }

                    isAssignedByRef = effect.IsAssigned;
                }
            }

            if (block.DescendantNodes().OfType<UsingStatementSyntax>().Any(x => IsDisposedByUsing(x, block)))
            {
                return true;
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
                    !IsReassignedAfter(setter, invocation))
                {
                    return true;
                }
            }

            if (setter.DescendantNodes().OfType<UsingStatementSyntax>().Any(x => x is { Expression: { } resource } &&
                                                                                 (DisposeCall.IsDisposing(x, symbol, semanticModel, cancellationToken) ||
                                                                                  DisposeCall.IsDisposing(x, property, semanticModel, cancellationToken)) &&
                                                                                 !IsReassignedAfter(setter, resource)))
            {
                return true;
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

        bool IsKnownToRunBefore(ExpressionSyntax node, SyntaxNode scope)
        {
            return node.IsExecutedBefore(expression) != ExecutedBefore.No &&
                   !IsInNestedAnonymousFunction(node, scope) &&
                   !IsInTypeDeclarationNextToTopLevelStatements(node, scope) &&
                   !IsOutsideLocalFunctionOfExpression(node) &&
                   !IsInLocalFunctionNotContainingExpression(node, scope) &&
                   !IsLocalRedeclaredInLoopBefore(node, scope) &&
                   !IsLocalRedeclaredAfterJump(node);
        }

        bool IsDisposedByUsing(UsingStatementSyntax usingStatement, SyntaxNode scope)
        {
            // The statement using (x) { x = null; } disposes the value that x had when it started, also when x is assigned in it.
            // A value that is returned in it is not disposed yet.
            return usingStatement.Expression is { } resource &&
                   !resource.Contains(expression) &&
                   (!usingStatement.Contains(expression) || IsAssigning()) &&
                   IsKnownToRunBefore(resource, scope) &&
                   DisposeCall.IsDisposing(usingStatement, symbol, semanticModel, cancellationToken) &&
                   IsSameInstance(resource) &&
                   !IsReassignedAfter(scope, resource);
        }

        bool IsAssigning()
        {
            return expression is AssignmentExpressionSyntax ||
                   (expression is InvocationExpressionSyntax { ArgumentList.Arguments: { } arguments } && arguments.Any(x => x.RefKindKeyword.IsEither(SyntaxKind.RefKeyword, SyntaxKind.OutKeyword)));
        }

        // What a call such as Release(ref x) does with the value of the symbol, null when the symbol is not a ref or out argument.
        RefArgumentEffect? FindRefEffect(InvocationExpressionSyntax invocation)
        {
            if (invocation == expression ||
                invocation.ArgumentList.Arguments.FirstOrDefault(x => IsRefOrOutOfSymbol(x)) is not { } argument)
            {
                return null;
            }

            return refArgumentEffects.Find(invocation, argument, semanticModel, cancellationToken);

            bool IsRefOrOutOfSymbol(ArgumentSyntax argument)
            {
                return argument.RefKindKeyword.IsEither(SyntaxKind.RefKeyword, SyntaxKind.OutKeyword) &&
                       semanticModel.TryGetSymbol(argument.Expression, cancellationToken, out var candidate) &&
                       SymbolComparer.Equal(candidate, symbol) &&
                       IsSameInstance(argument.Expression);
            }
        }

        bool IsSameInstance(ExpressionSyntax resource)
        {
            // The same member of another object holds another value: using (other.x) { } x = null.
            if (symbol.IsStatic ||
                symbol is not (IFieldSymbol or IPropertySymbol) ||
                resource is not MemberAccessExpressionSyntax { Expression: not (ThisExpressionSyntax or BaseExpressionSyntax) })
            {
                return true;
            }

            return expression is AssignmentExpressionSyntax { Left: { } assigned } &&
                   MemberPath.Equals(resource, assigned);
        }

        bool IsDisposedByHelper(InvocationExpressionSyntax invocation)
        {
            // A method of the same instance, such as Close() or Reset(), that disposes the member and does not assign it a new created value.
            // A captured parameter of a primary constructor is like a field, the methods of the instance do not see another parameter.
            // A static method has no instance, it can only dispose a static member. It cannot be overridden and can be called with the name of its type.
            if (symbol is not (IFieldSymbol or IPropertySymbol or IParameterSymbol) ||
                semanticModel.GetSymbolSafe(invocation, cancellationToken) is not IMethodSymbol method ||
                (method.IsStatic && !symbol.IsStatic) ||
                (!method.IsStatic && !IsCalledOnThis(invocation)) ||
                IsOverridable(invocation, method) ||
                !method.TrySingleDeclaration(cancellationToken, out MethodDeclarationSyntax? declaration))
            {
                return false;
            }

            // The static methods that the helper calls can dispose or assign a static member too.
            var searchScope = symbol.IsStatic ? SearchScope.Type : SearchScope.Instance;
            using var disposeWalker = DisposeWalker.Borrow(declaration, searchScope, semanticModel, cancellationToken);
            if (!disposeWalker.Invocations.Any(x => !IsInNestedAnonymousFunction(x.Invocation, declaration) &&
                                                    x.IsDisposing(symbol, semanticModel, cancellationToken)) &&
                !disposeWalker.UsingStatements.Any(x => !IsInNestedAnonymousFunction(x, declaration) &&
                                                        DisposeCall.IsDisposing(x, symbol, semanticModel, cancellationToken)) &&
                !IsReleasedByRefIn(declaration))
            {
                return false;
            }

            using var assignmentWalker = AssignmentExecutionWalker.For(symbol, declaration, searchScope, semanticModel, cancellationToken);
            return !assignmentWalker.Assignments.Any(x => IsCreation(x.Right, semanticModel, cancellationToken));
        }

        // The helper passes the member to a method such as Release(ref x), and no other call gives it a value.
        bool IsReleasedByRefIn(MethodDeclarationSyntax declaration)
        {
            if (!IsAssigning())
            {
                return false;
            }

            using var walker = InvocationWalker.Borrow(declaration);
            var effects = walker.Invocations.Where(x => !IsInNestedAnonymousFunction(x, declaration))
                                            .Select(x => FindRefEffect(x))
                                            .OfType<RefArgumentEffect>()
                                            .ToArray();
            return effects.Any(x => x.IsReleased) &&
                   effects.All(x => x.IsReleased || !x.IsAssigned);
        }

        static bool IsCalledOnThis(InvocationExpressionSyntax invocation) => invocation.Expression is IdentifierNameSyntax or MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax or BaseExpressionSyntax };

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

        bool IsLocalRedeclaredInLoopBefore(SyntaxNode dispose, SyntaxNode scope)
        {
            // A dispose after the expression only runs before it through the back edge of a loop.
            // When the local is declared inside the body of that loop, the back edge declares a new instance.
            // An assignment is about the previous value of the local, which this does not apply to.
            if (symbol is not ILocalSymbol ||
                expression is AssignmentExpressionSyntax ||
                dispose.SpanStart < expression.SpanStart ||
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
                    return body.Contains(dispose) &&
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

        bool IsLocalRedeclaredAfterJump(SyntaxNode dispose)
        {
            // A dispose followed by continue or break only runs before the expression when a loop starts another iteration.
            // When the local is declared inside the body of that loop, the iteration declares a new instance.
            return symbol is ILocalSymbol { DeclaringSyntaxReferences: { Length: 1 } references } &&
                   dispose.FirstAncestor<StatementSyntax>() is { } disposeStatement &&
                   expression.FirstAncestor<StatementSyntax>() is { } statement &&
                   Gu.Roslyn.AnalyzerExtensions.Scope.IsSkippedByJump(disposeStatement, statement, out var loop) &&
                   (loop is null || (loop is ForStatementSyntax { Statement: { } body } ? body : loop).Contains(references[0].GetSyntax(cancellationToken)));
        }

        bool IsExchangedWithCreation(DisposeCall disposeCall)
        {
            // Interlocked.Exchange(ref x, new T())?.Dispose() disposes the previous value of x, x then holds the created value.
            // A returned value is not the disposed one after any exchange.
            return disposeCall.FindExchangedValue(semanticModel, cancellationToken) is { } value &&
                   (!IsAssigning() || IsCreation(value, semanticModel, cancellationToken));
        }

        bool IsReassignedAfter(SyntaxNode scope, ExpressionSyntax dispose)
        {
            // The dispose is the call, or the resource of a using statement: its value is read before the body runs.
            var disposeStatement = dispose.Parent as UsingStatementSyntax ?? (StatementSyntax?)dispose.FirstAncestor<ExpressionStatementSyntax>();
            using var walker = AssignmentWalker.Borrow(scope);
            foreach (var assignment in walker.Assignments)
            {
                if (assignment.TryFirstAncestor(out StatementSyntax? statement) &&
                    IsBetweenDisposeAndExpression(statement) &&
                    semanticModel.TryGetSymbol(assignment.Left, cancellationToken, out var assigned) &&
                    SymbolComparer.Equal(assigned, symbol) &&
                    //// Any other value means that the disposed value is not the one that is returned. An assignment is about the created value that it replaces.
                    (!IsAssigning() || IsCreation(assignment.Right, semanticModel, cancellationToken)))
                {
                    return true;
                }
            }

            return false;

            bool IsBetweenDisposeAndExpression(StatementSyntax assignStatement)
            {
                return assignStatement.IsExecutedBefore(expression) switch
                {
                    ExecutedBefore.Yes when dispose.IsExecutedBefore(assignStatement) == ExecutedBefore.Yes => true,
                    ExecutedBefore.No => false,
                    _ => AlwaysFollowsDispose(),
                };

                // The assignment may be skipped, but then the dispose is skipped too.
                bool AlwaysFollowsDispose()
                {
                    return disposeStatement is not null &&
                           !assignStatement.Contains(expression) &&
                           !(dispose.SpanStart < expression.SpanStart && expression.SpanStart < assignStatement.SpanStart) &&
                           Gu.Roslyn.AnalyzerExtensions.Scope.IsAlwaysFollowedBy(disposeStatement, assignStatement);
                }
            }
        }
    }
}
