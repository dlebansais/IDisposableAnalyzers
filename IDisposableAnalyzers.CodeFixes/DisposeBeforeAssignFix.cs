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
            switch (syntaxRoot?.FindNode(diagnostic.Location.SourceSpan))
            {
                // A member that implements only IAsyncDisposable cannot be disposed synchronously.
                case AssignmentExpressionSyntax { Left: { } left }
                    when IsAsyncOnly(left):
                case ArgumentSyntax { Expression: { } expression }
                    when IsAsyncOnly(expression):
                    break;
                case AssignmentExpressionSyntax { Left: { } left } assignment:
                    context.RegisterCodeFix(
                        "Dispose before re-assigning.",
                        (editor, cancellationToken) => DisposeBefore(editor, left, assignment, cancellationToken),
                        "Dispose before re-assigning.",
                        diagnostic);
                    break;
                case ArgumentSyntax { Expression: { } expression } argument:
                    context.RegisterCodeFix(
                        "Dispose before re-assigning.",
                        (editor, cancellationToken) => DisposeBefore(editor, expression, argument, cancellationToken),
                        "Dispose before re-assigning.",
                        diagnostic);
                    break;
            }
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

    private static void DisposeBefore(DocumentEditor editor, ExpressionSyntax disposable, SyntaxNode location, CancellationToken cancellationToken)
    {
        switch (location)
        {
            case AssignmentExpressionSyntax { Parent: { } }:
            case ArgumentSyntax { Parent: { } }:
            case InvocationExpressionSyntax { Parent: { } }:
            case CastExpressionSyntax { Parent: { } }:
            case ParenthesizedExpressionSyntax { Parent: { } }:
            case TupleExpressionSyntax { Parent: AssignmentExpressionSyntax or ArgumentSyntax }:
                DisposeBefore(editor, disposable, location.Parent, cancellationToken);
                break;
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
                when OutermostLabel(statement) is { Parent: BlockSyntax or SwitchSectionSyntax } labeled:
                // The dispose call goes between the label and the statement so that a goto to the label runs it too.
                // It takes only the indentation and the line break of the statement, which keeps its comments.
                editor.ReplaceNode(
                    statement,
                    IDisposableFactory.DisposeStatement(disposable, editor.SemanticModel, cancellationToken)
                                      .WithLeadingTrivia(statement.GetLeadingTrivia().Reverse().TakeWhile(x => x.IsKind(SyntaxKind.WhitespaceTrivia)).Reverse())
                                      .WithTrailingTrivia(statement.GetTrailingTrivia().Where(x => x.IsKind(SyntaxKind.EndOfLineTrivia))));
                editor.InsertAfter(labeled, statement);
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
                    x => x.PrependStatements(IDisposableFactory.DisposeStatement(disposable, editor.SemanticModel, cancellationToken)));
                break;
            case ArgumentListSyntax { Parent: InvocationExpressionSyntax invocation }:
                DisposeBefore(editor, disposable, invocation, cancellationToken);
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
            case ArrowExpressionClauseSyntax { Parent: AccessorDeclarationSyntax accessor }
                when accessor.IsKind(SyntaxKind.SetAccessorDeclaration):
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
            default:
                throw new ArgumentOutOfRangeException($"Dispose before code gen failed for {location.Kind()}, write an issue so we can add support.");
        }

        // An async method that returns a non-generic task-like type, such as Task or ValueTask, cannot return a value.
        bool ReturnsNothing(SyntaxNode declaration)
            => editor.SemanticModel.GetDeclaredSymbol(declaration, cancellationToken) is IMethodSymbol method &&
               (method.ReturnsVoid ||
                (method.IsAsync && method.ReturnType is INamedTypeSymbol { IsGenericType: false }));

        static StatementSyntax OutermostLabel(StatementSyntax statement)
        {
            while (statement.Parent is LabeledStatementSyntax labeled)
            {
                statement = labeled;
            }

            return statement;
        }
    }
}
