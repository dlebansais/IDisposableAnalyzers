namespace IDisposableAnalyzers;

using System.Collections.Generic;
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

internal static class Branch
{
    // False when the earlier node is in another branch than the node, or in a block that exits. The case when a loop runs both again is not handled.
    internal static bool CanRunAfter(SyntaxNode node, SyntaxNode earlier)
    {
        var isExiting = false;
        var child = earlier;
        foreach (var ancestor in earlier.Ancestors())
        {
            if (IsAround(ancestor))
            {
                return ancestor switch
                {
                    IfStatementSyntax { Else: { } elseClause } ifStatement
                        when child == ifStatement.Statement => !IsAround(elseClause),
                    ConditionalExpressionSyntax conditional
                        when child == conditional.WhenTrue => !IsAround(conditional.WhenFalse),
                    SwitchStatementSyntax switchStatement
                        when child is SwitchSectionSyntax section => !isExiting && JumpsToSectionOfNode(switchStatement, section),
                    SwitchStatementSyntax => true,
                    SwitchExpressionSyntax => child is not SwitchExpressionArmSyntax,
                    TryStatementSyntax => true,
                    _ => !isExiting,
                };
            }

            switch (ancestor)
            {
                case AnonymousFunctionExpressionSyntax:
                case LocalFunctionStatementSyntax:
                case MemberDeclarationSyntax:
                    return true;

                // An exception can leave the block before the exit.
                case TryStatementSyntax { Catches.Count: > 0 }:
                    isExiting = false;
                    break;
                case StatementSyntax statement
                    when IsExit(statement):
                    isExiting = true;
                    break;
            }

            child = ancestor;
        }

        return true;

        // Another section runs after the one of the earlier node only when goto case or goto default leads to it, directly or through other sections.
        bool JumpsToSectionOfNode(SwitchStatementSyntax switchStatement, SwitchSectionSyntax from)
        {
            var visited = new HashSet<SwitchSectionSyntax>();
            var pending = new Queue<SwitchSectionSyntax>();
            pending.Enqueue(from);
            while (pending.Count > 0)
            {
                var section = pending.Dequeue();
                foreach (var jump in section.DescendantNodes().OfType<GotoStatementSyntax>())
                {
                    // The jumps before the earlier node leave the section without running it.
                    if ((section == from && jump.SpanStart < earlier.SpanStart) ||
                        jump.FirstAncestorOrSelf<SwitchStatementSyntax>() != switchStatement ||
                        switchStatement.Sections.FirstOrDefault(x => IsTarget(x, jump)) is not { } target ||
                        !visited.Add(target))
                    {
                        continue;
                    }

                    if (IsAround(target))
                    {
                        return true;
                    }

                    pending.Enqueue(target);
                }
            }

            return false;
        }

        static bool IsTarget(SwitchSectionSyntax section, GotoStatementSyntax jump)
        {
            return jump.Kind() switch
            {
                SyntaxKind.GotoDefaultStatement => section.Labels.Any(x => x is DefaultSwitchLabelSyntax),
                SyntaxKind.GotoCaseStatement => section.Labels.Any(x => x is CaseSwitchLabelSyntax label && label.Value.IsEquivalentTo(jump.Expression)),
                _ => false,
            };
        }

        // Like candidate.Contains(node), without the time it takes to visit the ancestors of a deep node.
        bool IsAround(SyntaxNode candidate)
        {
            return candidate.Span.Contains(node.Span);
        }
    }

    internal static bool IsExit(StatementSyntax statement)
    {
        return statement switch
        {
            ReturnStatementSyntax or ThrowStatementSyntax => true,
            BlockSyntax { Statements: { Count: > 0 } statements } block
                => statements.Last() is ReturnStatementSyntax or ThrowStatementSyntax &&
                   !block.DescendantNodes().Any(x => x is BreakStatementSyntax or ContinueStatementSyntax or GotoStatementSyntax),
            _ => false,
        };
    }
}
