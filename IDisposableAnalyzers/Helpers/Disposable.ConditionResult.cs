namespace IDisposableAnalyzers;

using System;
using System.Collections.Generic;
using System.Linq;

using Gu.Roslyn.AnalyzerExtensions;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

internal static partial class Disposable
{
    // True when the condition of the if statement creates the instance, and the usage is in the branch that runs then, as in if (TryOpen(path, out var stream)) { using (stream) { } }
    // The other branch only runs when there is no instance.
    private static bool IsInBranchWhereCreated(IfStatementSyntax ifStatement, SyntaxNode? creation, ExpressionSyntax usage, string name)
    {
        if (creation is null ||
            !ifStatement.Condition.Contains(creation) ||
            ifStatement.Condition.Contains(usage))
        {
            return false;
        }

        var isInStatement = ifStatement.Statement.Contains(usage);
        switch (creation)
        {
            // Only a null check tells whether the assigned value is an instance.
            case AssignmentExpressionSyntax assignment:
                var assigned = OutermostParentheses(assignment);
                return assigned.Parent is ExpressionSyntax check &&
                       NullCheckResult(check, x => x == assigned) is { } isNotNull &&
                       ConditionResult(check, isNotNull, ifStatement.Condition, name) == isInStatement;
            case ArgumentSyntax { Parent: ArgumentListSyntax { Parent: InvocationExpressionSyntax invocation } }:
                var call = OutermostParentheses(invocation);
                if (call is { Parent: ConditionalAccessExpressionSyntax conditionalAccess } &&
                    conditionalAccess.WhenNotNull == call)
                {
                    call = OutermostParentheses(conditionalAccess);
                }

                // The meaning of a status such as 0 or Status.Ok is not known, so the branch that handles the instance is taken for the one where it is created.
                if (call.Parent is ExpressionSyntax comparison &&
                    IsComparisonWithStatus(comparison))
                {
                    return ConditionResult(comparison, value: true, ifStatement.Condition, name) == isInStatement ||
                           ConditionResult(comparison, value: false, ifStatement.Condition, name) == isInStatement;
                }

                return ConditionResult(call, value: true, ifStatement.Condition, name) == isInStatement;
            default:
                return false;
        }

        static bool IsComparisonWithStatus(ExpressionSyntax expression)
        {
            return expression switch
            {
                BinaryExpressionSyntax { RawKind: (int)SyntaxKind.EqualsExpression or (int)SyntaxKind.NotEqualsExpression } binary
                    => BooleanLiteral(binary.Left) is null &&
                       BooleanLiteral(binary.Right) is null,
                BinaryExpressionSyntax { RawKind: (int)SyntaxKind.LessThanExpression or (int)SyntaxKind.LessThanOrEqualExpression or (int)SyntaxKind.GreaterThanExpression or (int)SyntaxKind.GreaterThanOrEqualExpression }
                    => true,
                IsPatternExpressionSyntax { Pattern: ConstantPatternSyntax pattern }
                    => BooleanLiteral(pattern.Expression) is null,
                IsPatternExpressionSyntax
                    => true,
                _ => false,
            };
        }
    }

    // True when the usage in the condition is always evaluated, and is not an argument of a method that can refuse the instance.
    private static bool IsHandedOffAlways(ExpressionSyntax usage, ExpressionSyntax condition, Recursion recursion)
    {
        return AncestorsInCondition(usage, condition).All(x => !IsSkippable(x.Parent, x) && !CanRefuse(x));

        // Interlocked.CompareExchange(ref location, value, comparand), and methods such as TryAdd(key, value) or Add(item) of a set, tell whether they took the instance.
        bool CanRefuse(SyntaxNode node)
        {
            return node is InvocationExpressionSyntax invocation &&
                   recursion.SemanticModel.TryGetSymbol(invocation, recursion.CancellationToken, out var method) &&
                   (method is { Name: "CompareExchange" } ||
                    (method is { ReturnType.SpecialType: SpecialType.System_Boolean } &&
                     (method.Name == "Add" || method.Name.StartsWith("Try", StringComparison.Ordinal))));
        }

        static bool IsSkippable(SyntaxNode? parent, SyntaxNode child)
        {
            return parent switch
            {
                BinaryExpressionSyntax { RawKind: (int)SyntaxKind.LogicalAndExpression or (int)SyntaxKind.LogicalOrExpression or (int)SyntaxKind.CoalesceExpression } binary
                    => binary.Right == child,
                AssignmentExpressionSyntax { RawKind: (int)SyntaxKind.CoalesceAssignmentExpression } assignment
                    => assignment.Right == child,
                ConditionalExpressionSyntax conditional
                    => conditional.Condition != child,
                ConditionalAccessExpressionSyntax conditionalAccess
                    => conditionalAccess.WhenNotNull == child,
                SwitchExpressionSyntax switchExpression
                    => switchExpression.GoverningExpression != child,
                AnonymousFunctionExpressionSyntax
                    => true,
                _ => false,
            };
        }
    }

    // True when the condition is false if a && or || operator does not evaluate the operand that contains the usage.
    private static bool IsFalseWhenSkipped(ExpressionSyntax usage, ExpressionSyntax condition, string name)
    {
        return AncestorsInCondition(usage, condition).All(x => x.Parent is not BinaryExpressionSyntax { RawKind: (int)SyntaxKind.LogicalAndExpression or (int)SyntaxKind.LogicalOrExpression } binary ||
                                                               binary.Right != x ||
                                                               ConditionResult(binary, binary.IsKind(SyntaxKind.LogicalOrExpression), condition, name) == false);
    }

    // The usage and its ancestors, up to the condition.
    private static IEnumerable<SyntaxNode> AncestorsInCondition(ExpressionSyntax usage, ExpressionSyntax condition) => usage.AncestorsAndSelf().TakeWhile(x => x != condition.Parent);

    // The value of the condition when the expression in it was evaluated to the value, or null when it depends on something else.
    private static bool? ConditionResult(ExpressionSyntax expression, bool value, ExpressionSyntax condition, string name)
    {
        while (expression != condition)
        {
            switch (expression.Parent)
            {
                case ParenthesizedExpressionSyntax:
                    break;
                case PrefixUnaryExpressionSyntax { RawKind: (int)SyntaxKind.LogicalNotExpression }:
                    value = !value;
                    break;

                // The right operand decides, unless it only checks that there is an instance.
                case BinaryExpressionSyntax { RawKind: (int)SyntaxKind.LogicalAndExpression } logicalAnd
                    when value &&
                         logicalAnd.Left == expression &&
                         NullCheckResult(logicalAnd.Right, x => IsVariable(x, name)) != true:
                    return null;
                case BinaryExpressionSyntax { RawKind: (int)SyntaxKind.LogicalOrExpression } logicalOr
                    when !value &&
                         logicalOr.Left == expression &&
                         NullCheckResult(logicalOr.Right, x => IsVariable(x, name)) != false:
                    return null;
                case BinaryExpressionSyntax { RawKind: (int)SyntaxKind.LogicalAndExpression or (int)SyntaxKind.LogicalOrExpression }:
                    break;
                case BinaryExpressionSyntax { RawKind: (int)SyntaxKind.EqualsExpression } equals
                    when BooleanLiteral(equals.Left == expression ? equals.Right : equals.Left) is { } literal:
                    value = value == literal;
                    break;
                case BinaryExpressionSyntax { RawKind: (int)SyntaxKind.NotEqualsExpression } notEquals
                    when BooleanLiteral(notEquals.Left == expression ? notEquals.Right : notEquals.Left) is { } literal:
                    value = value != literal;
                    break;
                case IsPatternExpressionSyntax { Pattern: ConstantPatternSyntax pattern }
                    when BooleanLiteral(pattern.Expression) is { } literal:
                    value = value == literal;
                    break;
                default:
                    return null;
            }

            expression = (ExpressionSyntax)expression.Parent;
        }

        return value;
    }

    // True when the variable is known to be null if the condition has the value: x is not null || other is only false when x is null.
    private static bool IsNullWhen(bool conditionValue, ExpressionSyntax condition, SyntaxNode? creation, string name)
    {
        return condition switch
        {
            ParenthesizedExpressionSyntax parenthesized
                => IsNullWhen(conditionValue, parenthesized.Expression, creation, name),
            PrefixUnaryExpressionSyntax { RawKind: (int)SyntaxKind.LogicalNotExpression } logicalNot
                => IsNullWhen(!conditionValue, logicalNot.Operand, creation, name),

            // x is not null || (x = Create()).IsEmpty: the check on the left is about the previous value.
            BinaryExpressionSyntax { RawKind: (int)SyntaxKind.LogicalAndExpression or (int)SyntaxKind.LogicalOrExpression } binary
                when creation is not null && binary.Right.Contains(creation)
                => IsNullWhen(conditionValue, binary.Right, creation, name),

            // Both operands of || are false when the result is false, and both operands of && are true when the result is true.
            BinaryExpressionSyntax { RawKind: (int)SyntaxKind.LogicalAndExpression or (int)SyntaxKind.LogicalOrExpression } binary
                when binary.IsKind(SyntaxKind.LogicalAndExpression) == conditionValue
                => IsNullWhen(conditionValue, binary.Left, creation, name) ||
                   IsNullWhen(conditionValue, binary.Right, creation, name),
            BinaryExpressionSyntax { RawKind: (int)SyntaxKind.LogicalAndExpression or (int)SyntaxKind.LogicalOrExpression } binary
                => IsNullWhen(conditionValue, binary.Left, creation, name) &&
                   IsNullWhen(conditionValue, binary.Right, creation, name),
            _ => NullCheckResult(condition, x => IsVariable(x, name)) == !conditionValue,
        };
    }

    private static bool IsVariable(ExpressionSyntax candidate, string name) => candidate is IdentifierNameSyntax identifier && identifier.Identifier.ValueText == name;

    // True for x != null, false for x == null and null when the expression is not a null check of x.
    private static bool? NullCheckResult(ExpressionSyntax expression, Func<ExpressionSyntax, bool> isChecked)
    {
        return expression switch
        {
            ParenthesizedExpressionSyntax parenthesized
                => NullCheckResult(parenthesized.Expression, isChecked),
            BinaryExpressionSyntax { RawKind: (int)SyntaxKind.EqualsExpression or (int)SyntaxKind.NotEqualsExpression } binary
                when (IsNull(binary.Right) && isChecked(binary.Left)) ||
                     (IsNull(binary.Left) && isChecked(binary.Right))
                => binary.IsKind(SyntaxKind.NotEqualsExpression),
            IsPatternExpressionSyntax { Pattern: ConstantPatternSyntax pattern } isPattern
                when IsNull(pattern.Expression) && isChecked(isPattern.Expression)
                => false,
            IsPatternExpressionSyntax { Pattern: UnaryPatternSyntax { Pattern: ConstantPatternSyntax pattern } } isPattern
                when IsNull(pattern.Expression) && isChecked(isPattern.Expression)
                => true,
            IsPatternExpressionSyntax { Pattern: RecursivePatternSyntax { Type: null, PositionalPatternClause: null, PropertyPatternClause.Subpatterns.Count: 0 } } isPattern
                when isChecked(isPattern.Expression)
                => true,
            _ when NullValue.IsObjectCheck(expression, out var value, out var isNotNull) && isChecked(value)
                => isNotNull,
            _ => null,
        };

        static bool IsNull(ExpressionSyntax candidate) => candidate.IsKind(SyntaxKind.NullLiteralExpression);
    }

    private static bool? BooleanLiteral(ExpressionSyntax expression)
    {
        return expression.Kind() switch
        {
            SyntaxKind.TrueLiteralExpression => true,
            SyntaxKind.FalseLiteralExpression => false,
            _ => null,
        };
    }

    private static ExpressionSyntax OutermostParentheses(ExpressionSyntax expression)
    {
        while (expression.Parent is ParenthesizedExpressionSyntax parenthesized)
        {
            expression = parenthesized;
        }

        return expression;
    }
}
