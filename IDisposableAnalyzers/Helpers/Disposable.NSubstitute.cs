namespace IDisposableAnalyzers;

using System.Linq;

using Gu.Roslyn.AnalyzerExtensions;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

internal static partial class Disposable
{
    // A call that configures or checks a substitute of NSubstitute, such as factory.Create().Returns(x) or factory.Received().Create(), creates nothing.
    private static bool IsSetupOrCheckOfSubstitute(ExpressionSyntax candidate, Recursion recursion)
    {
        return candidate is InvocationExpressionSyntax call &&
               (IsSubstituteReturned(call, recursion) ||
                ((IsConfigured(call, recursion) ||
                  IsChecked(call, recursion) ||
                  IsInSubstituteCalls(call, recursion)) &&
                 recursion.SemanticModel.GetSymbolSafe(call, recursion.CancellationToken) is IMethodSymbol { IsStatic: false } method &&
                 (method.IsAbstract || method.IsVirtual || method.IsOverride)));
    }

    // The call is followed by a method such as Returns, directly or at the end of a chain of calls as in connection.CreateCommand().ExecuteReader().Returns(x).
    private static bool IsConfigured(InvocationExpressionSyntax call, Recursion recursion)
    {
        ExpressionSyntax current = call;
        while (true)
        {
            switch (current.Parent)
            {
                case MemberAccessExpressionSyntax { Parent: InvocationExpressionSyntax invocation } memberAccess
                    when memberAccess.Expression == current:
                    if (IsConfiguration(invocation))
                    {
                        return true;
                    }

                    current = invocation;
                    break;
                case MemberAccessExpressionSyntax memberAccess
                    when memberAccess.Expression == current:
                    current = memberAccess;
                    break;
                case ParenthesizedExpressionSyntax parenthesized:
                    current = parenthesized;
                    break;
                case PostfixUnaryExpressionSyntax { RawKind: (int)SyntaxKind.SuppressNullableWarningExpression } suppressed:
                    current = suppressed;
                    break;
                case ArgumentSyntax { Parent: ArgumentListSyntax { Parent: InvocationExpressionSyntax invocation } argumentList } argument
                    when argumentList.Arguments[0] == argument:
                    return IsConfiguration(invocation) &&
                           recursion.SemanticModel.GetSymbolSafe(invocation, recursion.CancellationToken) is IMethodSymbol { IsExtensionMethod: true, ReducedFrom: null };
                default:
                    return false;
            }
        }

        bool IsConfiguration(InvocationExpressionSyntax invocation)
        {
            return invocation.TryGetMethodName(out var name) &&
                   (IsNameReturningSubstitute(name) ||
                    name is "Returns"
                        or "ReturnsForAll"
                        or "ReturnsForAnyArgs"
                        or "ReturnsNull"
                        or "ReturnsNullForAnyArgs"
                        or "Throws"
                        or "ThrowsForAnyArgs"
                        or "ThrowsAsync"
                        or "ThrowsAsyncForAnyArgs") &&
                   IsNSubstituteMethod(invocation, recursion);
        }
    }

    // The call is made on the result of a method such as Received, directly or through other calls.
    private static bool IsChecked(InvocationExpressionSyntax call, Recursion recursion)
    {
        ExpressionSyntax current = call.Expression;
        while (true)
        {
            switch (current)
            {
                case InvocationExpressionSyntax invocation:
                    if (IsSubstituteReturned(invocation, recursion))
                    {
                        return true;
                    }

                    current = invocation.Expression;
                    break;
                case MemberAccessExpressionSyntax memberAccess:
                    current = memberAccess.Expression;
                    break;
                case ParenthesizedExpressionSyntax parenthesized:
                    current = parenthesized.Expression;
                    break;
                case PostfixUnaryExpressionSyntax { RawKind: (int)SyntaxKind.SuppressNullableWarningExpression } suppressed:
                    current = suppressed.Operand;
                    break;
                default:
                    return false;
            }
        }
    }

    // The lambda of Received.InOrder and of When only names the calls that are checked or configured.
    private static bool IsInSubstituteCalls(InvocationExpressionSyntax call, Recursion recursion)
    {
        return call.Ancestors().FirstOrDefault(x => x is AnonymousFunctionExpressionSyntax or MemberDeclarationSyntax) is AnonymousFunctionExpressionSyntax { Parent: ArgumentSyntax { Parent: ArgumentListSyntax { Parent: InvocationExpressionSyntax invocation } } } &&
               invocation.TryGetMethodName(out var name) &&
               name is "InOrder" or "When" or "WhenForAnyArgs" &&
               IsNSubstituteMethod(invocation, recursion);
    }

    // Received and Configure return the substitute, so that the next call checks or configures it.
    private static bool IsSubstituteReturned(InvocationExpressionSyntax invocation, Recursion recursion)
    {
        return invocation.TryGetMethodName(out var name) &&
               IsNameReturningSubstitute(name) &&
               IsNSubstituteMethod(invocation, recursion);
    }

    private static bool IsNameReturningSubstitute(string name)
    {
        return name is "Configure" or "Received" or "ReceivedWithAnyArgs" or "DidNotReceive" or "DidNotReceiveWithAnyArgs";
    }

    private static bool IsNSubstituteMethod(InvocationExpressionSyntax invocation, Recursion recursion)
    {
        var containingNamespace = recursion.SemanticModel.GetSymbolSafe(invocation, recursion.CancellationToken)?.ContainingNamespace;
        while (containingNamespace is { ContainingNamespace: { IsGlobalNamespace: false } parent })
        {
            containingNamespace = parent;
        }

        return containingNamespace is { Name: "NSubstitute" };
    }
}
