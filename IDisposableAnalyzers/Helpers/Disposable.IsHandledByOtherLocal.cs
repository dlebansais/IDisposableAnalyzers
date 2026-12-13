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
    // True when the value assigned to a local or parameter is another local or parameter that disposes the instance or gives it away, as in using var file = File.OpenRead(path); Stream stream = file;
    // The instance is checked where the other local gets it. A use through the assigned symbol does not count: it is the one that is checked.
    internal static bool IsHandledByOtherLocal(ExpressionSyntax value, ISymbol assignedSymbol, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        // The value of an out argument is the one that the method assigns.
        if (assignedSymbol.ContainingType is not { } containingType ||
            value.Parent is ArgumentSyntax { RefKindKeyword.RawKind: (int)SyntaxKind.OutKeyword })
        {
            return false;
        }

        using var recursion = Recursion.Borrow(containingType, semanticModel, cancellationToken);
        using var visited = PooledSet<ISymbol>.Borrow();
        _ = visited.Add(assignedSymbol);
        return IsHandledByOtherLocal(value, visited, recursion);
    }

    private static bool IsHandledByOtherLocal(ExpressionSyntax value, PooledSet<ISymbol> visited, Recursion recursion)
    {
        return Operands(value, recursion).All(x => IsHandledLocal(x) || !IsCreation(x, recursion.SemanticModel, recursion.CancellationToken));

        bool IsHandledLocal(ExpressionSyntax operand)
        {
            return operand is IdentifierNameSyntax identifier &&
                   recursion.SemanticModel.TryGetSymbol(identifier, recursion.CancellationToken, out var symbol) &&
                   LocalOrParameter.TryCreate(symbol, out var source) &&
                   (!visited.Add(symbol) ||
                    IsHandledAfter(source, identifier, visited, recursion) ||
                    HasHandledValues(source, identifier));
        }

        // The other local is itself a second variable for the instance of a third one.
        bool HasHandledValues(LocalOrParameter source, IdentifierNameSyntax location)
        {
            if (source.Symbol is not ILocalSymbol)
            {
                return false;
            }

            using var walker = AssignedValueWalker.Borrow(location, recursion.SemanticModel, recursion.CancellationToken);
            return walker.Values.Count > 0 &&
                   walker.Values.All(x => x.Parent is EqualsValueClauseSyntax or AssignmentExpressionSyntax &&
                                          IsHandledByOtherLocal(x, visited, recursion));
        }
    }

    // True when the local or parameter disposes the instance that it has at the location, or gives it away, other than through one of the excluded symbols.
    private static bool IsHandledAfter(LocalOrParameter source, IdentifierNameSyntax location, PooledSet<ISymbol> excluded, Recursion recursion)
    {
        if (source.Symbol is IParameterSymbol { RefKind: not RefKind.None } ||
            (source.Symbol is ILocalSymbol local && IsDeclaredWithUsing(local, recursion.CancellationToken)))
        {
            return true;
        }

        // The usages before the last assignment, or after the next one, are those of other instances.
        using var walker = UsagesWalker.Borrow(source, recursion.SemanticModel, recursion.CancellationToken);
        SyntaxNode? assignment = null;
        var usages = new List<ExpressionSyntax>();
        foreach (var usage in walker.Usages)
        {
            if (!IsWritten(usage))
            {
                if (usage != location &&
                    !IsMovedToExcluded(usage))
                {
                    usages.Add(usage);
                }
            }
            else if (usage.SpanStart < location.SpanStart)
            {
                assignment = usage.Parent;
                usages.Clear();
            }
            else if (location.IsExecutedBefore(usage) != ExecutedBefore.No)
            {
                break;
            }
        }

        return !ShouldDispose(usages, () => ScopeOf(source, recursion.CancellationToken), source.Name, assignment ?? location, ShouldNotDispose, recursion);

        bool IsMovedToExcluded(ExpressionSyntax usage)
        {
            var outermost = Identity(usage, Restart(recursion)) ?? usage;
            var holder = outermost.Parent switch
            {
                EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax declarator } => recursion.SemanticModel.SemanticModelFor(declarator)?.GetDeclaredSymbol(declarator, recursion.CancellationToken),
                AssignmentExpressionSyntax { Left: { } left, Right: { } right } when right == outermost => recursion.SemanticModel.GetSymbolSafe(left, recursion.CancellationToken),
                _ => null,
            };

            return holder is not null &&
                   excluded.Contains(holder);
        }
    }

    // The expressions that can be the value, such as a and b in condition ? a : b.
    private static IEnumerable<ExpressionSyntax> Operands(ExpressionSyntax value, Recursion recursion)
    {
        var stack = new Stack<ExpressionSyntax>();
        stack.Push(value);
        while (stack.Count > 0)
        {
            var expression = stack.Pop();
            if (RecursiveValues.ImplicitUserDefinedConversion(expression, recursion.SemanticModel, recursion.CancellationToken) is not null)
            {
                yield return expression;
                continue;
            }

            switch (expression)
            {
                case ParenthesizedExpressionSyntax parenthesized:
                    stack.Push(parenthesized.Expression);
                    break;
                case PostfixUnaryExpressionSyntax { RawKind: (int)SyntaxKind.SuppressNullableWarningExpression } suppressed:
                    stack.Push(suppressed.Operand);
                    break;
                case CastExpressionSyntax cast
                    when recursion.SemanticModel.GetSymbolSafe(cast, recursion.CancellationToken) is not IMethodSymbol:
                    stack.Push(cast.Expression);
                    break;
                case BinaryExpressionSyntax { RawKind: (int)SyntaxKind.AsExpression } binary:
                    stack.Push(binary.Left);
                    break;
                case BinaryExpressionSyntax { RawKind: (int)SyntaxKind.CoalesceExpression } binary:
                    stack.Push(binary.Right);
                    stack.Push(binary.Left);
                    break;
                case ConditionalExpressionSyntax conditional:
                    stack.Push(conditional.WhenFalse);
                    stack.Push(conditional.WhenTrue);
                    break;
                case SwitchExpressionSyntax switchExpression:
                    foreach (var arm in switchExpression.Arms)
                    {
                        stack.Push(arm.Expression);
                    }

                    break;
                default:
                    yield return expression;
                    break;
            }
        }
    }

    private static bool IsDeclaredWithUsing(ILocalSymbol local, CancellationToken cancellationToken)
    {
        return local.TrySingleDeclaration(cancellationToken, out var declaration) &&
               declaration is { Parent: VariableDeclarationSyntax { Parent: UsingStatementSyntax _ } }
                           or { Parent: VariableDeclarationSyntax { Parent: LocalDeclarationStatementSyntax { UsingKeyword.ValueText: "using" } } };
    }

    // True when the usage gives another value to the symbol.
    private static bool IsWritten(ExpressionSyntax usage)
    {
        return usage.Parent switch
        {
            AssignmentExpressionSyntax assignment => assignment.Left == usage,
            ArgumentSyntax { Parent: TupleExpressionSyntax { Parent: AssignmentExpressionSyntax assignment } tuple } => assignment.Left == tuple,
            ArgumentSyntax argument => argument.RefKindKeyword.IsEither(SyntaxKind.RefKeyword, SyntaxKind.OutKeyword),
            _ => false,
        };
    }
}
