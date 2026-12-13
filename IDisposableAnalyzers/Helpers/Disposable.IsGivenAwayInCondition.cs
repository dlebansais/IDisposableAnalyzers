namespace IDisposableAnalyzers;

using System.Collections.Generic;
using System.Linq;
using System.Threading;

using Gu.Roslyn.AnalyzerExtensions;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

internal static partial class Disposable
{
    // True for if (pool.TryReturn(x)) { return; } x.Dispose(); when nothing tells what the method does with the instance: it can keep it when the result is true.
    internal static bool IsGivenAwayInCondition(ILocalSymbol local, StatementSyntax disposeStatement, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        if (disposeStatement.Parent is not { } parent)
        {
            return false;
        }

        SyntaxNode scope = parent is GlobalStatementSyntax { Parent: { } compilationUnit } ? compilationUnit : parent;
        using var recursion = Recursion.Borrow(local.ContainingType, semanticModel, cancellationToken);
        using var walker = UsagesWalker.Borrow(new LocalOrParameter(local), semanticModel, cancellationToken);
        return walker.Usages.Any(x => x.SpanStart < disposeStatement.SpanStart &&
                                      CallWithUnknownEffect(x) is { } call &&
                                      ResultsOf(call).Any(result => IsLeavingWhenTrue(result)));

        // The call of a method without a body to read, such as an interface method or a delegate.
        InvocationExpressionSyntax? CallWithUnknownEffect(ExpressionSyntax usage)
        {
            return OutermostParentheses(usage).Parent is ArgumentSyntax { Parent: ArgumentListSyntax { Parent: InvocationExpressionSyntax invocation } } &&
                   semanticModel.TryGetSymbol(invocation, cancellationToken, out var method) &&
                   (method.IsAbstract || method.IsExtern || method.DeclaringSyntaxReferences.IsEmpty)
                       ? invocation
                       : null;
        }

        // The result itself, or the reads of the variable that keeps it.
        IEnumerable<ExpressionSyntax> ResultsOf(InvocationExpressionSyntax call)
        {
            var result = ResultOf(call);
            if (!IsBoolean(result))
            {
                return [];
            }

            return result.Parent switch
            {
                EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax declarator }
                    => Reads(declarator.Identifier.ValueText, result),
                AssignmentExpressionSyntax { RawKind: (int)SyntaxKind.SimpleAssignmentExpression, Left: IdentifierNameSyntax identifier, Parent: ExpressionStatementSyntax }
                    => Reads(identifier.Identifier.ValueText, result),
                _ => [result],
            };
        }

        IEnumerable<ExpressionSyntax> Reads(string name, ExpressionSyntax result)
        {
            return scope.DescendantNodes()
                        .OfType<IdentifierNameSyntax>()
                        .Where(x => x.Identifier.ValueText == name &&
                                    x.SpanStart > result.Span.End &&
                                    x.SpanStart < disposeStatement.SpanStart);
        }

        bool IsBoolean(ExpressionSyntax expression)
        {
            return semanticModel.GetTypeInfo(expression, cancellationToken).Type switch
            {
                { SpecialType: SpecialType.System_Boolean } => true,
                INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable => nullable.TypeArguments[0].SpecialType == SpecialType.System_Boolean,
                _ => false,
            };
        }

        // The branch that runs when the method returns true, or any branch when the condition depends on something else.
        bool IsLeavingWhenTrue(ExpressionSyntax result)
        {
            if (result.FirstAncestor<IfStatementSyntax>() is not { } ifStatement ||
                !ifStatement.Condition.Contains(result) ||
                !scope.Contains(ifStatement) ||
                ifStatement.Contains(disposeStatement))
            {
                return false;
            }

            return ConditionResult(result, value: true, ifStatement.Condition, local.Name) switch
            {
                true => IsLeaving(ifStatement.Statement),
                false => ifStatement.Else is { } elseClause && IsLeaving(elseClause),
                null => IsLeaving(ifStatement.Statement) || (ifStatement.Else is { } elseClause && IsLeaving(elseClause)),
            };
        }

        // A throw does not count: the caller does not expect the method to keep the instance then.
        bool IsLeaving(SyntaxNode branch)
        {
            return branch.DescendantNodesAndSelf(x => x is not (AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax))
                         .Any(x => x switch
                         {
                             ReturnStatementSyntax or GotoStatementSyntax or YieldStatementSyntax { RawKind: (int)SyntaxKind.YieldBreakStatement } => true,
                             ContinueStatementSyntax => IsOutside(x.Ancestors().FirstOrDefault(IsLoop)),
                             BreakStatementSyntax => IsOutside(x.Ancestors().FirstOrDefault(ancestor => IsLoop(ancestor) || ancestor is SwitchStatementSyntax)),
                             _ => false,
                         });
        }

        // The jump skips the dispose when the loop or switch statement that it leaves contains it.
        bool IsOutside(SyntaxNode? target) => target is not null && target.Contains(disposeStatement);

        static bool IsLoop(SyntaxNode node) => node is DoStatementSyntax or ForStatementSyntax or CommonForEachStatementSyntax or WhileStatementSyntax;

        // pool?.TryReturn(x), await pool.TryReturnAsync(x) and await pool.TryReturnAsync(x).ConfigureAwait(false) are the result of the call.
        static ExpressionSyntax ResultOf(InvocationExpressionSyntax call)
        {
            ExpressionSyntax result = OutermostParentheses(call);
            while (true)
            {
                switch (result.Parent)
                {
                    case ConditionalAccessExpressionSyntax conditionalAccess
                        when conditionalAccess.WhenNotNull == result:
                        result = OutermostParentheses(conditionalAccess);
                        break;
                    case MemberAccessExpressionSyntax { Name.Identifier.ValueText: "ConfigureAwait", Parent: InvocationExpressionSyntax configureAwait }:
                        result = OutermostParentheses(configureAwait);
                        break;
                    case AwaitExpressionSyntax awaitExpression:
                        return OutermostParentheses(awaitExpression);
                    default:
                        return result;
                }
            }
        }
    }
}
