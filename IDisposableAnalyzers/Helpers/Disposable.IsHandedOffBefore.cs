namespace IDisposableAnalyzers;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

using Gu.Roslyn.AnalyzerExtensions;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

internal static partial class Disposable
{
    // True when something else owns the value that a local, parameter or member loses at the location, an assignment or a call that has it as a ref or out argument.
    // The owner is the new value, as in stream = new GZipStream(stream, mode), or it received the value in a statement that always runs before the location.
    // The assigned expression is the one written at the location. Its symbol is not the assigned symbol for a property that has a backing field.
    internal static bool IsHandedOffBefore(ISymbol assignedSymbol, ExpressionSyntax assigned, ExpressionSyntax location, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        var containingType = semanticModel.GetEnclosingSymbol(location.SpanStart, cancellationToken)?.ContainingType ?? assignedSymbol.ContainingType;

        // The members in an object initializer are those of the created instance.
        if (containingType is null ||
            location.Parent is InitializerExpressionSyntax)
        {
            return false;
        }

        var writtenSymbol = semanticModel.GetSymbolSafe(assigned, cancellationToken);
        using var recursion = Recursion.Borrow(containingType, semanticModel, cancellationToken);
        return IsOwnedByNewValue() ||
               IsGivenAwayBefore();

        bool IsOwnedByNewValue()
        {
            return location switch
            {
                AssignmentExpressionSyntax assignment => KeepsValue(assignment.Right),
                InvocationExpressionSyntax invocation => IsGivenToOwnerIn(invocation),
                _ => false,
            };
        }

        // Each result of the expression owns the previous value, or is the previous value.
        bool KeepsValue(ExpressionSyntax expression)
        {
            return expression switch
            {
                ParenthesizedExpressionSyntax parenthesized => KeepsValue(parenthesized.Expression),
                PostfixUnaryExpressionSyntax { RawKind: (int)SyntaxKind.SuppressNullableWarningExpression } suppressed => KeepsValue(suppressed.Operand),
                ConditionalExpressionSyntax conditional => KeepsValue(conditional.WhenTrue) && KeepsValue(conditional.WhenFalse),
                SwitchExpressionSyntax switchExpression => switchExpression.Arms.All(x => KeepsValue(x.Expression)),
                ThrowExpressionSyntax => true,
                _ => IsValue(expression) || IsGivenToOwnerIn(expression),
            };
        }

        bool IsGivenToOwnerIn(ExpressionSyntax expression)
        {
            return expression.DescendantNodes()
                             .OfType<IdentifierNameSyntax>()
                             .Any(x => Value(x) is { } value &&
                                       IsAlwaysEvaluated(value, expression) &&
                                       IsGivenToOwner(value));
        }

        bool IsGivenToOwner(ExpressionSyntax value)
        {
            return DisposedByReturnValue(value, Restart(recursion), out _) ||
                   IsReceiverAcquiredByExtension(value, Restart(recursion)) ||
                   IsWrappedByExtension(value);
        }

        // An extension method declared in source that returns a new owner of its receiver. A method of a library is not known to do it.
        bool IsWrappedByExtension(ExpressionSyntax value)
        {
            return InvocationOn(value) is { } invocation &&
                   semanticModel.TryGetSymbol(invocation, cancellationToken, out var method) &&
                   OwnershipTransfer.Receiver(method) is { DeclaringSyntaxReferences.Length: > 0 } &&
                   DisposedByReturnValue(invocation, Restart(recursion), out _);
        }

        // The statements are visited from the nearest one, until one that gives another value to the symbol.
        bool IsGivenAwayBefore()
        {
            for (SyntaxNode node = location; node.Parent is { } parent; node = parent)
            {
                switch (parent)
                {
                    case WhileStatementSyntax whileStatement
                        when node == whileStatement.Statement &&
                             IsMovedToLocalIn(whileStatement.Condition, isTrue: true, out _):
                        return true;

                    // Another run of the loop, or a jump to the label, can give another value to the symbol before the location.
                    case WhileStatementSyntax or DoStatementSyntax or ForStatementSyntax or CommonForEachStatementSyntax or LabeledStatementSyntax:
                    case AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax or (MemberDeclarationSyntax and not GlobalStatementSyntax):
                        return false;
                    case UsingStatementSyntax usingStatement
                        when node == usingStatement.Statement &&
                             ((SyntaxNode?)usingStatement.Declaration ?? usingStatement.Expression) is { } resource:
                        if (IsGivenAwayIn(resource, out var isAssignedInResource) ||
                            isAssignedInResource)
                        {
                            return !isAssignedInResource;
                        }

                        break;
                    case IfStatementSyntax ifStatement
                        when node != ifStatement.Condition:
                        if (IsMovedToLocalIn(ifStatement.Condition, node == ifStatement.Statement, out var isAssignedInCondition) ||
                            isAssignedInCondition)
                        {
                            return !isAssignedInCondition;
                        }

                        break;
                    case SwitchStatementSyntax switchStatement
                        when node != switchStatement.Expression:
                        if (IsMovedToLocalIn(switchStatement.Expression, isTrue: null, out var isAssignedInExpression) ||
                            isAssignedInExpression)
                        {
                            return !isAssignedInExpression;
                        }

                        break;
                    case BlockSyntax or SwitchSectionSyntax or CompilationUnitSyntax:
                        foreach (var statement in StatementsBefore(node, parent))
                        {
                            if (statement is LabeledStatementSyntax)
                            {
                                return false;
                            }

                            if (IsGivenAwayIn(statement, out var isAssigned))
                            {
                                return true;
                            }

                            if (isAssigned)
                            {
                                return false;
                            }
                        }

                        break;
                }
            }

            return false;
        }

        // The value is moved to a local by the condition of the statement that contains the location. The branch of the location is the one that runs when the condition is true or false.
        bool IsMovedToLocalIn(ExpressionSyntax condition, bool? isTrue, out bool isAssigned)
        {
            isAssigned = false;
            foreach (var identifier in condition.DescendantNodesAndSelf().OfType<IdentifierNameSyntax>().Reverse())
            {
                if (Value(identifier) is not { } value)
                {
                    continue;
                }

                if (IsAssigned(value))
                {
                    isAssigned = true;
                    return false;
                }

                if (IsMovedToLocal(value, () => IsAlwaysEvaluatedInBranch(value, condition, isTrue)))
                {
                    return true;
                }
            }

            return false;
        }

        // A local that gets the value owns it when it is disposed or given away. A pattern variable can only be used where its pattern matched, so the value was always read.
        bool IsMovedToLocal(ExpressionSyntax value, Func<bool> isAlwaysEvaluated)
        {
            return !IsInAssignmentOfSymbol(value) &&
                   FindHolder(value, location, Restart(recursion), out var isPatternVariable) is { } holder &&
                   (isPatternVariable || isAlwaysEvaluated()) &&
                   IsHandledByHolder(holder, value, location, recursion);
        }

        bool IsGivenAwayIn(SyntaxNode statement, out bool isAssigned)
        {
            isAssigned = false;
            foreach (var identifier in statement.DescendantNodes().OfType<IdentifierNameSyntax>().Reverse())
            {
                if (Value(identifier) is not { } value)
                {
                    continue;
                }

                if (IsAssigned(value))
                {
                    isAssigned = true;
                    return false;
                }

                if (IsMovedToLocal(value, () => IsAlwaysEvaluated(value, statement)))
                {
                    return true;
                }

                // The usages of a declared local are checked above, with their place before or after the location.
                if (!IsInitializerOfLocal(value) &&
                    IsAlwaysEvaluated(value, statement) &&
                    !IsInAssignmentOfSymbol(value) &&
                    (IsGivenToOwner(value) || IsHandedOff(value, recursion)))
                {
                    return true;
                }
            }

            return false;
        }

        bool IsInitializerOfLocal(ExpressionSyntax value) => (Identity(value, Restart(recursion)) ?? value).Parent is EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax };

        // The assignment replaces the value after it is read.
        bool IsInAssignmentOfSymbol(ExpressionSyntax value)
        {
            return value.Ancestors()
                        .TakeWhile(x => x is not (StatementSyntax or AnonymousFunctionExpressionSyntax))
                        .Any(x => x switch
                        {
                            AssignmentExpressionSyntax { Left: { } left } => left.DescendantNodesAndSelf().OfType<IdentifierNameSyntax>().Any(i => Value(i) is { } other && IsAssigned(other)),
                            InvocationExpressionSyntax { ArgumentList.Arguments: { } arguments } => arguments.Any(a => a.RefKindKeyword.IsEither(SyntaxKind.RefKeyword, SyntaxKind.OutKeyword) && IsValue(a.Expression)),
                            _ => false,
                        });
        }

        // Nothing is lost when null is assigned to the symbol after its value is given away.
        bool IsAssigned(ExpressionSyntax value)
        {
            return value.Parent switch
            {
                AssignmentExpressionSyntax { Left: { } left, Right: { } right } => left == value && !right.IsEither(SyntaxKind.NullLiteralExpression, SyntaxKind.DefaultLiteralExpression),
                ArgumentSyntax { Parent: TupleExpressionSyntax tuple } => IsAssigned(tuple),
                ArgumentSyntax argument => argument.RefKindKeyword.IsEither(SyntaxKind.RefKeyword, SyntaxKind.OutKeyword),
                RefExpressionSyntax => true,
                ForEachVariableStatementSyntax forEach => forEach.Variable == value,
                _ => false,
            };
        }

        // The expression that reads or writes the symbol: x, this.x, y.x or Volatile.Read(ref x).
        ExpressionSyntax? Value(IdentifierNameSyntax identifier)
        {
            if (identifier.Identifier.ValueText != assignedSymbol.Name &&
                identifier.Identifier.ValueText != writtenSymbol?.Name)
            {
                return null;
            }

            var value = identifier.Parent is MemberAccessExpressionSyntax memberAccess && memberAccess.Name == identifier
                ? memberAccess
                : (ExpressionSyntax)identifier;
            if (!IsValue(value))
            {
                return null;
            }

            if (value.Parent is ArgumentSyntax { Parent.Parent: InvocationExpressionSyntax invocation } &&
                RefArgumentEffects.IsVolatileRead(invocation, semanticModel, cancellationToken))
            {
                return invocation;
            }

            return value;
        }

        bool IsValue(ExpressionSyntax expression)
        {
            if (expression is not (IdentifierNameSyntax or MemberAccessExpressionSyntax) ||
                semanticModel.GetSymbolSafe(expression, cancellationToken) is not { } symbol)
            {
                return false;
            }

            if (SymbolComparer.Equal(symbol, writtenSymbol))
            {
                return symbol.IsStatic ||
                       symbol is ILocalSymbol or IParameterSymbol ||
                       MemberPath.Equals(expression, assigned);
            }

            return SymbolComparer.Equal(symbol, assignedSymbol) &&
                   (symbol.IsStatic || (IsMemberOfThis(expression) && IsMemberOfThis(assigned)));
        }

        static bool IsMemberOfThis(ExpressionSyntax expression) => expression is IdentifierNameSyntax or MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax or BaseExpressionSyntax };

        static IEnumerable<StatementSyntax> StatementsBefore(SyntaxNode node, SyntaxNode container)
        {
            IEnumerable<StatementSyntax> statements = container switch
            {
                BlockSyntax block => block.Statements,
                SwitchSectionSyntax switchSection => switchSection.Statements,
                CompilationUnitSyntax compilationUnit => compilationUnit.Members.OfType<GlobalStatementSyntax>().Select(x => x.Statement),
                _ => [],
            };

            return statements.TakeWhile(x => x.SpanStart < node.SpanStart).Reverse();
        }
    }

    // True when the expression is evaluated each time the node that contains it runs to its end.
    private static bool IsAlwaysEvaluated(ExpressionSyntax expression, SyntaxNode container)
    {
        for (SyntaxNode node = expression; node != container; node = node.Parent)
        {
            if (node.Parent is null ||
                !IsAlwaysRunBy(node, node.Parent))
            {
                return false;
            }
        }

        return true;

        static bool IsAlwaysRunBy(SyntaxNode node, SyntaxNode parent)
        {
            return parent switch
            {
                ConditionalExpressionSyntax conditional => node == conditional.Condition,
                BinaryExpressionSyntax binary => node == binary.Left || binary.Kind() is not (SyntaxKind.LogicalAndExpression or SyntaxKind.LogicalOrExpression or SyntaxKind.CoalesceExpression),
                AssignmentExpressionSyntax assignment => node == assignment.Left || !assignment.IsKind(SyntaxKind.CoalesceAssignmentExpression),
                ConditionalAccessExpressionSyntax conditionalAccess => node == conditionalAccess.Expression,
                SwitchExpressionSyntax switchExpression => node == switchExpression.GoverningExpression,
                AnonymousFunctionExpressionSyntax or QueryExpressionSyntax => false,
                ExpressionSyntax => true,
                IfStatementSyntax ifStatement => node == ifStatement.Condition,
                SwitchStatementSyntax switchStatement => node == switchStatement.Expression,
                CommonForEachStatementSyntax forEach => node == forEach.Expression,
                TryStatementSyntax tryStatement => node == tryStatement.Finally || tryStatement.Catches.Count == 0,
                WhileStatementSyntax or DoStatementSyntax or ForStatementSyntax or LocalFunctionStatementSyntax or LabeledStatementSyntax => false,
                SwitchSectionSyntax or CatchClauseSyntax or ElseClauseSyntax => false,
                _ => true,
            };
        }
    }
}
