namespace IDisposableAnalyzers;

using System.Linq;

using Gu.Roslyn.AnalyzerExtensions;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

internal static partial class Disposable
{
    // The local that gets the value: var x = value, x = value, value is { } x, or switch (value) { case T x: } when the location is in this section.
    private static ILocalSymbol? FindHolder(ExpressionSyntax value, ExpressionSyntax location, Recursion recursion, out bool isPatternVariable)
    {
        var outermost = Identity(value, recursion) ?? value;
        var designation = outermost.Parent switch
        {
            IsPatternExpressionSyntax isPattern => Designation(isPattern.Pattern),
            SwitchStatementSyntax switchStatement when switchStatement.Expression == outermost => DesignationOfSection(switchStatement),
            _ => null,
        };

        isPatternVariable = designation is not null;
        return outermost.Parent switch
        {
            EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax declarator } => recursion.SemanticModel.GetDeclaredSymbol(declarator, recursion.CancellationToken) as ILocalSymbol,
            AssignmentExpressionSyntax { RawKind: (int)SyntaxKind.SimpleAssignmentExpression, Left: { } left, Right: { } right } when right == outermost => recursion.SemanticModel.GetSymbolSafe(left, recursion.CancellationToken) as ILocalSymbol,
            _ when designation is not null => recursion.SemanticModel.GetDeclaredSymbol(designation, recursion.CancellationToken) as ILocalSymbol,
            _ => null,
        };

        SingleVariableDesignationSyntax? DesignationOfSection(SwitchStatementSyntax switchStatement)
        {
            return switchStatement.Sections.FirstOrDefault(x => x.Contains(location)) switch
            {
                { Labels: { Count: 1 } labels } when labels[0] is CasePatternSwitchLabelSyntax label => Designation(label.Pattern),
                _ => null,
            };
        }

        // The variable that holds the whole value, not one of its properties.
        static SingleVariableDesignationSyntax? Designation(PatternSyntax pattern)
        {
            return pattern switch
            {
                DeclarationPatternSyntax declaration => declaration.Designation as SingleVariableDesignationSyntax,
                RecursivePatternSyntax recursive => recursive.Designation as SingleVariableDesignationSyntax,
                VarPatternSyntax varPattern => varPattern.Designation as SingleVariableDesignationSyntax,
                ParenthesizedPatternSyntax parenthesized => Designation(parenthesized.Pattern),
                UnaryPatternSyntax unary => Designation(unary.Pattern),
                BinaryPatternSyntax binary => Designation(binary.Left) ?? Designation(binary.Right),
                _ => null,
            };
        }
    }

    // True when the local that got the value is disposed or gives it away, after the location or in a statement that always runs before it.
    // The local must still hold the value then.
    private static bool IsHandledByHolder(ILocalSymbol holder, ExpressionSyntax value, ExpressionSyntax location, Recursion recursion)
    {
        if (holder.TrySingleDeclaration(recursion.CancellationToken, out var declaration) &&
            declaration is { Parent: VariableDeclarationSyntax { Parent: UsingStatementSyntax _ } }
                        or { Parent: VariableDeclarationSyntax { Parent: LocalDeclarationStatementSyntax { UsingKeyword.ValueText: "using" } } })
        {
            return true;
        }

        using var walker = UsagesWalker.Borrow(new LocalOrParameter(holder), recursion.SemanticModel, recursion.CancellationToken);
        var assignments = walker.Usages.Where(x => IsWritten(x) && !IsAssignmentOfValue(x)).ToArray();
        return walker.Usages.Any(x => !IsWritten(x) &&
                                      IsReached(x) &&
                                      !assignments.Any(a => IsWrittenBetween(a, x)) &&
                                      (Disposes(x, Restart(recursion)) ||
                                       DisposedByReturnValue(x, Restart(recursion), out _) ||
                                       IsHandedOff(x, recursion)));

        static bool IsWritten(ExpressionSyntax usage)
        {
            return usage.Parent switch
            {
                AssignmentExpressionSyntax assignment => assignment.Left == usage,
                ArgumentSyntax { Parent: TupleExpressionSyntax { Parent: AssignmentExpressionSyntax assignment } tuple } => assignment.Left == tuple,
                ArgumentSyntax argument => argument.RefKindKeyword.IsEither(SyntaxKind.RefKeyword, SyntaxKind.OutKeyword),
                _ => false,
            };
        }

        bool IsAssignmentOfValue(ExpressionSyntax usage) => usage.Parent is AssignmentExpressionSyntax { Right: { } right } && right.Contains(value);

        bool IsReached(ExpressionSyntax usage)
        {
            // The usages before the value is read run after the location in the next run of a loop.
            if (usage.SpanStart < value.SpanStart ||
                usage.SpanStart > location.Span.End)
            {
                return location.IsExecutedBefore(usage).IsEither(ExecutedBefore.Yes, ExecutedBefore.Maybe);
            }

            return usage.Ancestors().FirstOrDefault(x => x.Contains(location)) is { } container &&
                   IsAlwaysEvaluated(usage, container);
        }

        bool IsWrittenBetween(ExpressionSyntax assignment, ExpressionSyntax usage)
        {
            return usage.SpanStart < value.SpanStart
                ? assignment.SpanStart > value.SpanStart || assignment.SpanStart < usage.SpanStart
                : assignment.SpanStart > value.SpanStart &&
                  assignment.SpanStart < usage.SpanStart &&
                  assignment.IsExecutedBefore(usage) != ExecutedBefore.No;
        }
    }

    // True when the expression is evaluated each time the condition is true or false. The result is null when it is not known.
    private static bool IsAlwaysEvaluatedInBranch(ExpressionSyntax expression, ExpressionSyntax condition, bool? isTrue)
    {
        return condition switch
        {
            ParenthesizedExpressionSyntax parenthesized => IsAlwaysEvaluatedInBranch(expression, parenthesized.Expression, isTrue),
            BinaryExpressionSyntax { RawKind: (int)SyntaxKind.LogicalAndExpression } binary
                when isTrue == true
                => IsAlwaysEvaluatedInBranch(expression, binary.Left, isTrue) || IsAlwaysEvaluatedInBranch(expression, binary.Right, isTrue),
            BinaryExpressionSyntax { RawKind: (int)SyntaxKind.LogicalOrExpression } binary
                when isTrue == false
                => IsAlwaysEvaluatedInBranch(expression, binary.Left, isTrue) || IsAlwaysEvaluatedInBranch(expression, binary.Right, isTrue),
            _ => condition.Contains(expression) && IsAlwaysEvaluated(expression, condition),
        };
    }
}
