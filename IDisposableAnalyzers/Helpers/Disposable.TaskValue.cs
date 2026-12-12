namespace IDisposableAnalyzers;

using Gu.Roslyn.AnalyzerExtensions;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

internal static partial class Disposable
{
    // Task.WhenAll<T> passes the values of its tasks on in the array of its result. The overload for tasks of different types has no result, and WhenAny loses the value of the other tasks.
    private static InvocationExpressionSyntax? WhenAllWithResult(ArgumentSyntax argument, Recursion recursion)
    {
        return argument is { Parent: ArgumentListSyntax { Parent: InvocationExpressionSyntax invocation } } &&
               invocation.TryGetMethodName(out var name) &&
               name == "WhenAll" &&
               recursion.SemanticModel.GetSymbolSafe(invocation, recursion.CancellationToken) is IMethodSymbol { IsGenericMethod: true } method &&
               method.ContainingType == KnownSymbols.Task
                   ? invocation
                   : null;
    }

    // The lambda in task.ContinueWith(t => ...) of which the candidate is the task.
    private static AnonymousFunctionExpressionSyntax? Continuation(ExpressionSyntax candidate, Recursion recursion)
    {
        return InvocationOn(candidate) is { ArgumentList.Arguments: { Count: > 0 } arguments } invocation &&
               invocation.TryGetMethodName(out var name) &&
               name == "ContinueWith" &&
               arguments[0].Expression is AnonymousFunctionExpressionSyntax lambda &&
               recursion.SemanticModel.GetSymbolSafe(invocation, recursion.CancellationToken) is IMethodSymbol method &&
               method.ContainingType == KnownSymbols.TaskOfT
                   ? lambda
                   : null;
    }

    // The value of the task is the result of the parameter of the lambda.
    private static bool IsIgnoredByContinuation(AnonymousFunctionExpressionSyntax lambda, Recursion recursion)
    {
        var parameterSyntax = lambda switch
        {
            SimpleLambdaExpressionSyntax simple => simple.Parameter,
            ParenthesizedLambdaExpressionSyntax { ParameterList.Parameters: { Count: > 0 } parameters } => parameters[0],
            AnonymousMethodExpressionSyntax { ParameterList.Parameters: { Count: > 0 } parameters } => parameters[0],
            _ => null,
        };

        if (parameterSyntax is null ||
            recursion.SemanticModel.SemanticModelFor(parameterSyntax)?.GetDeclaredSymbol(parameterSyntax, recursion.CancellationToken) is not { } parameter)
        {
            return true;
        }

        using var walker = UsagesWalker.Borrow(parameter, lambda.Body, recursion.SemanticModel, recursion.CancellationToken);
        foreach (var usage in walker.Usages)
        {
            var isIgnored = IsReturnedByLambda(Identity(usage, recursion) ?? usage)
                ? lambda is { Parent: ArgumentSyntax { Parent: ArgumentListSyntax { Parent: InvocationExpressionSyntax continueWith } } } &&
                  Ignores(continueWith, recursion)
                : IgnoresTaskValue(usage, recursion);
            if (!isIgnored)
            {
                return false;
            }
        }

        return true;

        bool IsReturnedByLambda(ExpressionSyntax value)
        {
            return value.Parent == lambda ||
                   (value.Parent is ReturnStatementSyntax returnStatement &&
                    returnStatement.TryFirstAncestor(out AnonymousFunctionExpressionSyntax? function) &&
                    function == lambda);
        }
    }

    // A task or its value, which can be an array of values. The rules for locals do not check a value that comes from a task held by a variable, so its usages are followed here.
    private static bool IgnoresTaskValue(ExpressionSyntax candidate, Recursion recursion)
    {
        var value = Identity(candidate, recursion) ?? candidate;
        switch (value.Parent)
        {
            case EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax { Identifier.ValueText: not "_" } declarator }
                when recursion.SemanticModel.TryGetSymbol(declarator, recursion.CancellationToken, out ILocalSymbol? local):
                using (var temp = Recursion.Borrow(recursion.ContainingType, recursion.SemanticModel, recursion.CancellationToken))
                {
                    if (Disposes(value, temp))
                    {
                        return false;
                    }
                }

                using (var walker = UsagesWalker.Borrow(new LocalOrParameter(local), recursion.SemanticModel, recursion.CancellationToken))
                {
                    foreach (var usage in walker.Usages)
                    {
                        if (!IgnoresTaskValue(usage, recursion))
                        {
                            return false;
                        }
                    }
                }

                return true;

            // A method called on the array, such as ToList, can pass the values on.
            case MemberAccessExpressionSyntax { Parent: InvocationExpressionSyntax } memberAccess
                when memberAccess.Expression == value &&
                     recursion.SemanticModel.GetTypeInfoSafe(value, recursion.CancellationToken).Type is IArrayTypeSymbol:
                return false;
            default:
                return Ignores(value, recursion);
        }
    }
}
