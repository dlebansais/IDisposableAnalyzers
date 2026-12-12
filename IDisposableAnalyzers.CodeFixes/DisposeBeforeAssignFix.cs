namespace IDisposableAnalyzers;

using System;
using System.Collections.Immutable;
using System.Composition;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Gu.Roslyn.AnalyzerExtensions;
using Gu.Roslyn.CodeFixExtensions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Editing;
using Microsoft.CodeAnalysis.Formatting;

[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(DisposeBeforeAssignFix))]
[Shared]
internal class DisposeBeforeAssignFix : DocumentEditorCodeFixProvider
{
    public override ImmutableArray<string> FixableDiagnosticIds { get; } = ImmutableArray.Create(Descriptors.IDISP003DisposeBeforeReassigning.Id);

    protected override DocumentEditorFixAllProvider? FixAllProvider() => null;

    protected override async Task RegisterCodeFixesAsync(DocumentEditorCodeFixContext context)
    {
        var syntaxRoot = await context.Document.GetSyntaxRootAsync(context.CancellationToken)
                                               .ConfigureAwait(false);
        var semanticModel = await context.Document.GetSemanticModelAsync(context.CancellationToken)
                                                  .ConfigureAwait(false);
        foreach (var diagnostic in context.Diagnostics)
        {
            var node = syntaxRoot?.FindNode(diagnostic.Location.SourceSpan);

            // An assignment passed as an argument has the span of the argument.
            if (node is ArgumentSyntax { Expression: AssignmentExpressionSyntax nested })
            {
                node = nested;
            }

            switch (node)
            {
                // A member that implements only IAsyncDisposable cannot be disposed synchronously.
                case AssignmentExpressionSyntax { Left: { } left }
                    when IsAsyncOnly(left):
                case ArgumentSyntax { Expression: { } expression }
                    when IsAsyncOnly(expression):
                    break;
                case AssignmentExpressionSyntax { Left: { } left } assignment
                    when InsertionTarget(assignment) is { } target &&
                         !IsReadBefore(left, assignment, target):
                    context.RegisterCodeFix(
                        "Dispose before re-assigning.",
                        (editor, cancellationToken) => DisposeBefore(editor, left, target, cancellationToken),
                        "Dispose before re-assigning.",
                        diagnostic);
                    break;
                case ArgumentSyntax { Expression: { } expression } argument
                    when InsertionTarget(argument) is { } target &&
                         !IsReadBefore(expression, (SyntaxNode?)argument.FirstAncestor<InvocationExpressionSyntax>() ?? argument, target):
                    context.RegisterCodeFix(
                        "Dispose before re-assigning.",
                        (editor, cancellationToken) => DisposeBefore(editor, expression, target, cancellationToken),
                        "Dispose before re-assigning.",
                        diagnostic);
                    break;
            }
        }

        // The dispose call goes before the whole target, where an expression evaluated until the assignment is done, such as its right side, would read the disposed value.
        bool IsReadBefore(ExpressionSyntax assigned, SyntaxNode assignment, SyntaxNode target)
        {
            if (semanticModel?.GetSymbolInfo(assigned, context.CancellationToken).Symbol is not { } symbol)
            {
                return false;
            }

            return target.DescendantNodes(x => x.SpanStart < assignment.Span.End)
                         .OfType<IdentifierNameSyntax>()
                         .Any(x => x.Identifier.ValueText == symbol.Name &&
                                   x.SpanStart < assignment.Span.End &&
                                   !assigned.Contains(x) &&
                                   SymbolEqualityComparer.Default.Equals(semanticModel.GetSymbolInfo(x, context.CancellationToken).Symbol, symbol) &&
                                   (symbol.IsStatic || symbol is ILocalSymbol or IParameterSymbol || MemberPath.Equals(assigned, Path(x))) &&
                                   !IsInNameOf(x));
        }

        static ExpressionSyntax Path(IdentifierNameSyntax identifier)
        {
            return identifier.Parent is MemberAccessExpressionSyntax memberAccess && memberAccess.Name == identifier
                ? memberAccess
                : identifier;
        }

        bool IsInNameOf(IdentifierNameSyntax identifier)
        {
            return identifier.Ancestors()
                             .OfType<InvocationExpressionSyntax>()
                             .Any(x => x.Expression is IdentifierNameSyntax { Identifier.ValueText: "nameof" } &&
                                       semanticModel?.GetConstantValue(x, context.CancellationToken).HasValue == true);
        }

        // A field or property declared as object can hold values that implement only IAsyncDisposable.
        bool IsAsyncOnly(ExpressionSyntax disposable)
        {
            if (semanticModel is null)
            {
                return false;
            }

            if (semanticModel.TryGetSymbol(disposable, context.CancellationToken, out var symbol) &&
                FieldOrProperty.TryCreate(symbol, out var member))
            {
                return Disposable.IsAsyncOnly(member, semanticModel, context.CancellationToken);
            }

            return semanticModel.GetTypeInfo(disposable, context.CancellationToken).Type is { } type &&
                   Disposable.IsAsyncOnly(type, semanticModel.Compilation);
        }
    }

    // Walks up from the assignment to the statement, lambda or expression body that the dispose call goes in.
    // Returns null when the assignment is not evaluated exactly once each time that node runs, as in a loop condition or a conditional branch, or when the node has no supported shape.
    private static SyntaxNode? InsertionTarget(SyntaxNode node)
    {
        while (node is not (StatementSyntax or AnonymousFunctionExpressionSyntax or ArrowExpressionClauseSyntax))
        {
            if (node.Parent is not { } parent ||
                IsEvaluatedConditionally(node, parent) ||
                parent is not (ExpressionSyntax or StatementSyntax or ArrowExpressionClauseSyntax or ArgumentSyntax or BaseArgumentListSyntax or EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax } or VariableDeclaratorSyntax or VariableDeclarationSyntax or InterpolationSyntax or AnonymousObjectMemberDeclaratorSyntax or CollectionElementSyntax))
            {
                return null;
            }

            node = parent;
        }

        return IsSupported(node) ? node : null;

        static bool IsEvaluatedConditionally(SyntaxNode node, SyntaxNode parent)
            => parent switch
            {
                ConditionalExpressionSyntax conditional => node != conditional.Condition,
                BinaryExpressionSyntax binary => node == binary.Right && binary.Kind() is SyntaxKind.LogicalAndExpression or SyntaxKind.LogicalOrExpression or SyntaxKind.CoalesceExpression,
                AssignmentExpressionSyntax assignment => node == assignment.Right && assignment.IsKind(SyntaxKind.CoalesceAssignmentExpression),
                ConditionalAccessExpressionSyntax conditionalAccess => node == conditionalAccess.WhenNotNull,
                WhileStatementSyntax or DoStatementSyntax => true,
                ForStatementSyntax forStatement => node == forStatement.Condition || forStatement.Incrementors.Contains(node),
                ForEachVariableStatementSyntax forEach => node == forEach.Variable,
                _ => false,
            };

        static bool IsSupported(SyntaxNode node)
            => node switch
            {
                StatementSyntax { Parent: BlockSyntax or SwitchSectionSyntax or GlobalStatementSyntax { Parent: CompilationUnitSyntax } } => true,
                StatementSyntax { Parent: LabeledStatementSyntax } statement => OutermostLabel(statement) is { Parent: BlockSyntax or SwitchSectionSyntax or GlobalStatementSyntax { Parent: CompilationUnitSyntax } },
                StatementSyntax { Parent: IfStatementSyntax or ElseClauseSyntax or CommonForEachStatementSyntax or ForStatementSyntax or WhileStatementSyntax or DoStatementSyntax or UsingStatementSyntax or LockStatementSyntax or FixedStatementSyntax } => true,
                AnonymousFunctionExpressionSyntax => true,
                ArrowExpressionClauseSyntax { Parent: MethodDeclarationSyntax or LocalFunctionStatementSyntax or AccessorDeclarationSyntax or PropertyDeclarationSyntax or IndexerDeclarationSyntax } => true,
                _ => false,
            };
    }

    private static StatementSyntax OutermostLabel(StatementSyntax statement)
    {
        while (statement.Parent is LabeledStatementSyntax labeled)
        {
            statement = labeled;
        }

        return statement;
    }

    private static void DisposeBefore(DocumentEditor editor, ExpressionSyntax disposable, SyntaxNode location, CancellationToken cancellationToken)
    {
        switch (location)
        {
            case StatementSyntax { Parent: BlockSyntax or SwitchSectionSyntax } statement:
                editor.InsertBefore(statement, IDisposableFactory.DisposeStatement(disposable, editor.SemanticModel, cancellationToken));
                break;
            case StatementSyntax { Parent: GlobalStatementSyntax { Parent: CompilationUnitSyntax } globalStatement }:
                // Explicit trivia keeps the formatter from separating the global statements with blank lines.
                editor.InsertBefore(
                    globalStatement,
                    SyntaxFactory.GlobalStatement(
                        IDisposableFactory.DisposeStatement(disposable, editor.SemanticModel, cancellationToken)
                                          .WithLeadingTrivia(SyntaxFactory.TriviaList())
                                          .WithTrailingTrivia(SyntaxFactory.TriviaList(globalStatement.GetTrailingTrivia().Where(x => x.IsKind(SyntaxKind.EndOfLineTrivia))))));
                break;
            case StatementSyntax { Parent: LabeledStatementSyntax } statement
                when OutermostLabel(statement) is { Parent: BlockSyntax or SwitchSectionSyntax or GlobalStatementSyntax { Parent: CompilationUnitSyntax } } labeled:
                // The dispose call goes between the label and the statement so that a goto to the label runs it too.
                // It takes only the indentation and the line break of the statement, which keeps its comments.
                editor.ReplaceNode(
                    statement,
                    IDisposableFactory.DisposeStatement(disposable, editor.SemanticModel, cancellationToken)
                                      .WithLeadingTrivia(statement.GetLeadingTrivia().Reverse().TakeWhile(x => x.IsKind(SyntaxKind.WhitespaceTrivia)).Reverse())
                                      .WithTrailingTrivia(statement.GetTrailingTrivia().Where(x => x.IsKind(SyntaxKind.EndOfLineTrivia))));
                if (labeled.Parent is GlobalStatementSyntax labeledGlobalStatement)
                {
                    // In a top-level program, the statement moves to a global statement of its own.
                    editor.InsertAfter(labeledGlobalStatement, SyntaxFactory.GlobalStatement(statement));
                }
                else
                {
                    editor.InsertAfter(labeled, statement);
                }

                break;
            case StatementSyntax { Parent: IfStatementSyntax or ElseClauseSyntax or CommonForEachStatementSyntax or ForStatementSyntax or WhileStatementSyntax or DoStatementSyntax or UsingStatementSyntax or LockStatementSyntax or FixedStatementSyntax } statement:
                // An embedded statement without braces: wrap it in a block so that the dispose call runs on the same path.
                editor.ReplaceNode(
                    statement,
                    x => SyntaxFactory.Block(
                                          IDisposableFactory.DisposeStatement(disposable, editor.SemanticModel, cancellationToken),
                                          ((StatementSyntax)x).WithoutTrivia())
                                      .WithAdditionalAnnotations(Formatter.Annotation));
                break;
            case AnonymousFunctionExpressionSyntax lambda:
                editor.ReplaceNode(
                    lambda,
                    x => x.PrependStatements(
                        returnsValue: !ReturnsNothing(lambda),
                        IDisposableFactory.DisposeStatement(disposable, editor.SemanticModel, cancellationToken)));
                break;
            case ArrowExpressionClauseSyntax { Parent: MethodDeclarationSyntax method }
                when ReturnsNothing(method):
                editor.ReplaceNode(
                    method,
                    x => x.WithExpressionBody(null)
                          .WithSemicolonToken(SyntaxFactory.Token(SyntaxKind.None))
                          .WithBody(
                              SyntaxFactory.Block(
                                  IDisposableFactory.DisposeStatement(disposable, editor.SemanticModel, cancellationToken),
                                  SyntaxFactory.ExpressionStatement(x.ExpressionBody!.Expression))));
                break;
            case ArrowExpressionClauseSyntax { Parent: MethodDeclarationSyntax method }:
                editor.ReplaceNode(
                    method,
                    x => x.WithExpressionBody(null)
                          .WithSemicolonToken(SyntaxFactory.Token(SyntaxKind.None))
                          .WithBody(
                              SyntaxFactory.Block(
                                  IDisposableFactory.DisposeStatement(disposable, editor.SemanticModel, cancellationToken),
                                  SyntaxFactory.ReturnStatement(x.ExpressionBody!.Expression))));
                break;
            case ArrowExpressionClauseSyntax { Parent: LocalFunctionStatementSyntax localFunction }
                when ReturnsNothing(localFunction):
                editor.ReplaceNode(
                    localFunction,
                    x => x.WithExpressionBody(null)
                          .WithSemicolonToken(SyntaxFactory.Token(SyntaxKind.None))
                          .WithBody(
                              SyntaxFactory.Block(
                                  IDisposableFactory.DisposeStatement(disposable, editor.SemanticModel, cancellationToken),
                                  SyntaxFactory.ExpressionStatement(x.ExpressionBody!.Expression))));
                break;
            case ArrowExpressionClauseSyntax { Parent: LocalFunctionStatementSyntax localFunction }:
                editor.ReplaceNode(
                    localFunction,
                    x => x.WithExpressionBody(null)
                          .WithSemicolonToken(SyntaxFactory.Token(SyntaxKind.None))
                          .WithBody(
                              SyntaxFactory.Block(
                                  IDisposableFactory.DisposeStatement(disposable, editor.SemanticModel, cancellationToken),
                                  SyntaxFactory.ReturnStatement(x.ExpressionBody!.Expression))));
                break;
            case ArrowExpressionClauseSyntax { Parent: AccessorDeclarationSyntax accessor }
                when accessor.IsKind(SyntaxKind.GetAccessorDeclaration):
                editor.ReplaceNode(
                    accessor,
                    x => x.WithExpressionBody(null)
                          .WithSemicolonToken(SyntaxFactory.Token(SyntaxKind.None))
                          .WithBody(
                              SyntaxFactory.Block(
                                  IDisposableFactory.DisposeStatement(disposable, editor.SemanticModel, cancellationToken),
                                  SyntaxFactory.ReturnStatement(x.ExpressionBody!.Expression))));
                break;
            case ArrowExpressionClauseSyntax { Parent: AccessorDeclarationSyntax accessor }:
                editor.ReplaceNode(
                    accessor,
                    x => x.WithExpressionBody(null)
                          .WithSemicolonToken(SyntaxFactory.Token(SyntaxKind.None))
                          .WithBody(
                              SyntaxFactory.Block(
                                  IDisposableFactory.DisposeStatement(disposable, editor.SemanticModel, cancellationToken),
                                  SyntaxFactory.ExpressionStatement(x.ExpressionBody!.Expression))));
                break;
            case ArrowExpressionClauseSyntax { Parent: PropertyDeclarationSyntax property }:
                editor.ReplaceNode(
                    property,
                    x => x.WithExpressionBody(null)
                          .WithSemicolonToken(SyntaxFactory.Token(SyntaxKind.None))
                          .WithAccessorList(
                              SyntaxFactory.AccessorList(
                                  SyntaxFactory.SingletonList(
                                      SyntaxFactory.AccessorDeclaration(
                                          SyntaxKind.GetAccessorDeclaration,
                                          SyntaxFactory.Block(
                                              IDisposableFactory.DisposeStatement(disposable, editor.SemanticModel, cancellationToken),
                                              SyntaxFactory.ReturnStatement(
                                                  x.ExpressionBody!.Expression)))))));
                break;
            case ArrowExpressionClauseSyntax { Parent: IndexerDeclarationSyntax indexer }:
                editor.ReplaceNode(
                    indexer,
                    x => x.WithExpressionBody(null)
                          .WithSemicolonToken(SyntaxFactory.Token(SyntaxKind.None))
                          .WithAccessorList(
                              SyntaxFactory.AccessorList(
                                  SyntaxFactory.SingletonList(
                                      SyntaxFactory.AccessorDeclaration(
                                          SyntaxKind.GetAccessorDeclaration,
                                          SyntaxFactory.Block(
                                              IDisposableFactory.DisposeStatement(disposable, editor.SemanticModel, cancellationToken),
                                              SyntaxFactory.ReturnStatement(
                                                  x.ExpressionBody!.Expression)))))));
                break;
            default:
                throw new ArgumentOutOfRangeException($"Dispose before code gen failed for {location.Kind()}, write an issue so we can add support.");
        }

        // An async method that returns a non-generic task-like type, such as Task or ValueTask, cannot return a value.
        // A lambda has no declared symbol: its method symbol comes from the symbol info.
        bool ReturnsNothing(SyntaxNode declaration)
            => (declaration is AnonymousFunctionExpressionSyntax
                   ? editor.SemanticModel.GetSymbolInfo(declaration, cancellationToken).Symbol
                   : editor.SemanticModel.GetDeclaredSymbol(declaration, cancellationToken)) is IMethodSymbol method &&
               (method.ReturnsVoid ||
                (method.IsAsync && method.ReturnType is INamedTypeSymbol { IsGenericType: false }));
    }
}
