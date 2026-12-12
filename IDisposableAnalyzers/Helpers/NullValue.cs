namespace IDisposableAnalyzers;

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
}
