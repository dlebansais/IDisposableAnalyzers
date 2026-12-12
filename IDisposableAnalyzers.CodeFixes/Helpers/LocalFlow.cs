namespace IDisposableAnalyzers;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

using Gu.Roslyn.AnalyzerExtensions;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

// A using statement disposes the value of a local at the end of its block, and the local of a using declaration is read-only.
// These checks tell if the rest of the code can live with that.
internal static class LocalFlow
{
    // True when the local is assigned, or passed by reference, anywhere in the scope except in its own declaration: CS1656 and CS1657 for a using variable.
    internal static bool IsWritten(ISymbol local, SyntaxNode scope, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        return References(local, scope, semanticModel, cancellationToken).Any(x => IsWrite(x, semanticModel, cancellationToken));
    }

    // x = y = value and y = value in x = y = value.
    internal static IEnumerable<AssignmentExpressionSyntax> Assignments(ExpressionSyntax expression)
    {
        while (true)
        {
            switch (expression)
            {
                case ParenthesizedExpressionSyntax parenthesized:
                    expression = parenthesized.Expression;
                    break;
                case AssignmentExpressionSyntax assignment:
                    yield return assignment;
                    expression = assignment.Right;
                    break;
                default:
                    yield break;
            }
        }
    }

    // The locals and parameters that receive the value of x = y = value.
    internal static IEnumerable<ISymbol> Assigned(ExpressionSyntax expression, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        return Assignments(expression).Select(x => semanticModel.GetSymbolInfo(x.Left, cancellationToken).Symbol)
                                      .Where(x => x is ILocalSymbol or IParameterSymbol)
                                      .OfType<ISymbol>();
    }

    // True for a field, a property or an element of a collection, which keeps the value.
    internal static bool IsAssignedToMember(ExpressionSyntax expression, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        return Assignments(expression).Any(x => x.Left is ElementAccessExpressionSyntax ||
                                                semanticModel.GetSymbolInfo(x.Left, cancellationToken).Symbol is IFieldSymbol or IPropertySymbol);
    }

    // True when the statements, from the first one to the end of their block, return or store the value, or give it to another local that is read outside these statements.
    internal static bool IsHandedOff(ISymbol symbol, StatementSyntax first, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        if (Container(first) is not { } container)
        {
            return true;
        }

        // A local declared in a switch section is in scope in the other sections too.
        var scope = container is SwitchSectionSyntax { Parent: { } switchStatement } ? switchStatement : container;
        var holders = new HashSet<ISymbol>(SymbolEqualityComparer.Default);
        return Disposable.HandsOff(symbol, scope, IsAfterOrInOtherFunction, holders, semanticModel, cancellationToken) ||
               holders.Any(x => !SymbolEqualityComparer.Default.Equals(x, symbol) &&
                                IsDeclaredOutside(x) &&
                                IsReadOutside(x, first, semanticModel, cancellationToken));

        bool IsAfterOrInOtherFunction(SyntaxNode node) => node.SpanStart >= first.SpanStart || Function(node) != Function(first);

        bool IsDeclaredOutside(ISymbol holder) => !holder.DeclaringSyntaxReferences.Any(x => x.Span.Start >= first.SpanStart && container.Span.Contains(x.Span));
    }

    // True when the value that the symbol has in the statements, from the first one to the end of their block, can be read outside these statements.
    internal static bool IsReadOutside(ISymbol symbol, StatementSyntax first, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        var container = Container(first);
        var last = container switch
        {
            BlockSyntax block => block.Statements.Last(),
            SwitchSectionSyntax switchSection => switchSection.Statements.Last(),
            CompilationUnitSyntax compilationUnit => compilationUnit.Members.OfType<GlobalStatementSyntax>().Last().Statement,
            _ => first,
        };

        if (semanticModel.AnalyzeDataFlow(first, last) is not { Succeeded: true } dataFlow ||
            dataFlow.DataFlowsOut.Contains(symbol, SymbolEqualityComparer.Default))
        {
            return true;
        }

        return !IsDeclaredIn(container) &&
               IsReadInOtherFunction(symbol, first, node => node.SpanStart >= first.SpanStart && node.Span.End <= last.Span.End, semanticModel, cancellationToken);

        // Each execution of the block has its own instance of the local.
        bool IsDeclaredIn(SyntaxNode? block)
        {
            return block is { } &&
                   symbol.DeclaringSyntaxReferences.TrySingle(out var reference) &&
                   reference.GetSyntax(cancellationToken) is var declaration &&
                   symbol switch
                   {
                       ILocalSymbol => declaration.FirstAncestorOrSelf<StatementSyntax>() is { } statement && Container(statement) == block,
                       _ => symbol.ContainingSymbol.DeclaringSyntaxReferences.Any(x => x.GetSyntax(cancellationToken) is not TypeDeclarationSyntax and var function && function == block.Parent),
                   };
        }
    }

    // True when the value that the condition gives to the symbol can be read after the block has run.
    internal static bool IsReadAfter(ISymbol symbol, IfStatementSyntax ifStatement, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        if (semanticModel.AnalyzeDataFlow(ifStatement) is not { Succeeded: true } dataFlow ||
            (dataFlow.DataFlowsOut.Contains(symbol, SymbolEqualityComparer.Default) && !AlwaysReturns(ifStatement.Statement)))
        {
            return true;
        }

        return IsReadInOtherFunction(symbol, ifStatement, node => ifStatement.Span.Contains(node.Span), semanticModel, cancellationToken);

        // Only the path where the condition is false reaches the statements after, and a catch or finally block of an enclosing try statement.
        bool AlwaysReturns(StatementSyntax statement)
        {
            return semanticModel.AnalyzeControlFlow(statement) is { Succeeded: true, EndPointIsReachable: false } controlFlow &&
                   controlFlow.ExitPoints.All(x => x.IsKind(SyntaxKind.ReturnStatement)) &&
                   !ifStatement.Ancestors().TakeWhile(x => !IsFunction(x)).Any(x => x is TryStatementSyntax);
        }
    }

    // The flow analysis follows one function, and another function that reads the symbol can run later.
    // A lambda in the statements is assumed to run there, a local function can be called from anywhere.
    private static bool IsReadInOtherFunction(ISymbol symbol, StatementSyntax statement, Func<SyntaxNode, bool> isInside, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        if (!LocalOrParameter.TryCreate(symbol, out var localOrParameter) ||
            !localOrParameter.TryGetScope(cancellationToken, out var scope) ||
            !(symbol is ILocalSymbol ? symbol : symbol.ContainingSymbol).DeclaringSyntaxReferences.TrySingle(out var declaration))
        {
            return true;
        }

        var function = Function(statement);
        var isCaptured = Function(declaration.GetSyntax(cancellationToken)) != function;
        return References(symbol, scope, semanticModel, cancellationToken).Any(x => !IsAssigned(x) && IsReadLater(x));

        bool IsReadLater(IdentifierNameSyntax reference)
        {
            var other = Function(reference);
            return isInside(reference)
                ? other != function && other is LocalFunctionStatementSyntax
                : other != function || isCaptured;
        }
    }

    private static IEnumerable<IdentifierNameSyntax> References(ISymbol symbol, SyntaxNode scope, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        return scope.DescendantNodes()
                    .OfType<IdentifierNameSyntax>()
                    .Where(x => x.Identifier.ValueText == symbol.Name &&
                                SymbolEqualityComparer.Default.Equals(semanticModel.GetSymbolInfo(x, cancellationToken).Symbol, symbol));
    }

    private static bool IsWrite(ExpressionSyntax expression, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        return IsAssigned(expression) ||
               expression.Parent switch
               {
                   ParenthesizedExpressionSyntax parent => IsWrite(parent, semanticModel, cancellationToken),
                   AssignmentExpressionSyntax { Left: { } left } => left == expression,
                   PrefixUnaryExpressionSyntax parent => parent.Kind() is SyntaxKind.PreIncrementExpression or SyntaxKind.PreDecrementExpression or SyntaxKind.AddressOfExpression,
                   PostfixUnaryExpressionSyntax parent => parent.Kind() is SyntaxKind.PostIncrementExpression or SyntaxKind.PostDecrementExpression,
                   RefExpressionSyntax => true,
                   ArgumentSyntax { RefKindKeyword: { } keyword } => keyword.IsKind(SyntaxKind.RefKeyword),

                   // A member of a structure is a part of the local, and an extension method can take its receiver by reference.
                   MemberAccessExpressionSyntax parent when parent.Expression == expression
                       => semanticModel.GetSymbolInfo(parent, cancellationToken).Symbol switch
                       {
                           IFieldSymbol { IsStatic: false } => semanticModel.GetTypeInfo(expression, cancellationToken).Type is { IsValueType: true } &&
                                                               IsWrite(parent, semanticModel, cancellationToken),
                           IMethodSymbol { ReducedFrom.Parameters: { Length: > 0 } parameters } => parameters[0].RefKind == RefKind.Ref,
                           _ => false,
                       },
                   _ => false,
               };
    }

    // The previous value is not read.
    private static bool IsAssigned(ExpressionSyntax expression)
    {
        return expression.Parent switch
        {
            AssignmentExpressionSyntax parent => parent.Left == expression && parent.IsKind(SyntaxKind.SimpleAssignmentExpression),
            ForEachVariableStatementSyntax parent => parent.Variable == expression,
            ArgumentSyntax { Parent: TupleExpressionSyntax tuple } => IsAssigned(tuple),
            ArgumentSyntax { RefKindKeyword: { } keyword } => keyword.IsKind(SyntaxKind.OutKeyword),
            _ => false,
        };
    }

    private static SyntaxNode? Container(StatementSyntax statement) => statement.Parent is GlobalStatementSyntax { Parent: { } compilationUnit } ? compilationUnit : statement.Parent;

    private static SyntaxNode? Function(SyntaxNode node)
    {
        return node.AncestorsAndSelf().FirstOrDefault(x => IsFunction(x)) switch
        {
            GlobalStatementSyntax { Parent: { } compilationUnit } => compilationUnit,
            { } function => function,
            null => null,
        };
    }

    private static bool IsFunction(SyntaxNode node) => node is AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax or AccessorDeclarationSyntax or MemberDeclarationSyntax or CompilationUnitSyntax;
}
