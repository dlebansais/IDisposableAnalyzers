namespace IDisposableAnalyzers;

using System.Diagnostics.CodeAnalysis;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

internal static class NullValue
{
    // True for null and default, with parentheses, a cast or the null-forgiving operator around them.
    internal static bool Is(ExpressionSyntax expression)
    {
        return expression switch
        {
            LiteralExpressionSyntax => expression.IsKind(SyntaxKind.NullLiteralExpression) ||
                                       expression.IsKind(SyntaxKind.DefaultLiteralExpression),
            DefaultExpressionSyntax => true,
            ParenthesizedExpressionSyntax parenthesized => Is(parenthesized.Expression),
            CastExpressionSyntax cast => Is(cast.Expression),
            PostfixUnaryExpressionSyntax postfix => postfix.IsKind(SyntaxKind.SuppressNullableWarningExpression) &&
                                                    Is(postfix.Operand),
            _ => false,
        };
    }

    // True for x is object and x is not object, which only check for null when x has a reference type.
    internal static bool IsObjectCheck(ExpressionSyntax expression, [NotNullWhen(true)] out ExpressionSyntax? value, out bool isNotNull)
    {
        switch (expression)
        {
            case BinaryExpressionSyntax { RawKind: (int)SyntaxKind.IsExpression } isExpression
                when IsObject(isExpression.Right):
                value = isExpression.Left;
                isNotNull = true;
                return true;
            case IsPatternExpressionSyntax { Pattern: UnaryPatternSyntax { RawKind: (int)SyntaxKind.NotPattern, Pattern: TypePatternSyntax pattern } } isPattern
                when IsObject(pattern.Type):
                value = isPattern.Expression;
                isNotNull = false;
                return true;
            default:
                value = null;
                isNotNull = false;
                return false;
        }

        static bool IsObject(ExpressionSyntax type) => type is PredefinedTypeSyntax { Keyword.RawKind: (int)SyntaxKind.ObjectKeyword };
    }
}
