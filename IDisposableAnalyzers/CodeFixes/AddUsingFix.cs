namespace IDisposableAnalyzers;

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Composition;
using System.Diagnostics.CodeAnalysis;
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

[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(AddUsingFix))]
[Shared]
internal class AddUsingFix : DocumentEditorCodeFixProvider
{
    public override ImmutableArray<string> FixableDiagnosticIds { get; } = ImmutableArray.Create(
        Descriptors.IDISP001DisposeCreated.Id,
        Descriptors.IDISP004DoNotIgnoreCreated.Id,
        Descriptors.IDISP017PreferUsing.Id);

    protected override DocumentEditorFixAllProvider FixAllProvider() => DocumentEditorFixAllProvider.Solution;

    protected override async Task RegisterCodeFixesAsync(DocumentEditorCodeFixContext context)
    {
        var syntaxRoot = await context.Document.GetSyntaxRootAsync(context.CancellationToken)
                                      .ConfigureAwait(false);

        foreach (var diagnostic in context.Diagnostics)
        {
            if (diagnostic.Id == Descriptors.IDISP001DisposeCreated.Id)
            {
                if (syntaxRoot?.FindNode(diagnostic.Location.SourceSpan) is ArgumentSyntax argument &&
                    argument is { Parent: ArgumentListSyntax { Parent: InvocationExpressionSyntax { Parent: IfStatementSyntax { Statement: BlockSyntax ifBlock } } } })
                {
                    if (argument is { Expression: DeclarationExpressionSyntax { Designation: SingleVariableDesignationSyntax { Identifier: { } identifier } } })
                    {
                        context.RegisterCodeFix(
                            "Add using to end of block.",
                            (editor, _) => editor.ReplaceNode(
                                ifBlock,
                                x => SyntaxFactory.Block(
                                    SyntaxFactory.UsingStatement(
                                        null,
                                        SyntaxFactory.IdentifierName(identifier),
                                        x.WithAdditionalAnnotations(Formatter.Annotation)))),
                            "Add using to end of block.",
                            diagnostic);
                    }
                    else if (argument is { Expression: { } expression })
                    {
                        context.RegisterCodeFix(
                            "Add using to end of block.",
                            (editor, _) => editor.ReplaceNode(
                                ifBlock,
                                x => SyntaxFactory.Block(
                                    SyntaxFactory.UsingStatement(
                                        null,
                                        expression,
                                        x.WithAdditionalAnnotations(Formatter.Annotation)))),
                            "Add using to end of block.",
                            diagnostic);
                    }
                }
                else if (syntaxRoot is { } &&
                         syntaxRoot.TryFindNodeOrAncestor(diagnostic, out StatementSyntax? statement))
                {
                    switch (statement)
                    {
                        case LocalDeclarationStatementSyntax { Declaration: { }, Parent: BlockSyntax _ } localDeclaration:
                            context.RegisterCodeFix(
                                "using",
                                (editor, _) => editor.ReplaceNode(
                                    localDeclaration,
                                    x => x.WithUsingKeyword(SyntaxFactory.Token(SyntaxKind.UsingKeyword)
                                                                 .WithLeadingTrivia(x.Declaration.GetLeadingTrivia()))
                                                                 .WithDeclaration(x.Declaration.WithLeadingTrivia(SyntaxFactory.TriviaList()))),
                                "using",
                                diagnostic);

                            context.RegisterCodeFix(
                                "Add using to end of block.",
                                (editor, _) => AddUsingToEndOfBlock(editor, localDeclaration),
                                "Add using to end of block.",
                                diagnostic);
                            break;
                        case LocalDeclarationStatementSyntax { Declaration: { }, Parent: SwitchSectionSyntax _ } localDeclaration:
                            context.RegisterCodeFix(
                                "Add using to end of block.",
                                (editor, _) => AddUsingToEndOfBlock(editor, localDeclaration),
                                "Add using to end of block.",
                                diagnostic);
                            break;
                        case ExpressionStatementSyntax { Parent: BlockSyntax _ } expressionStatement:
                            context.RegisterCodeFix(
                                "Add using to end of block.",
                                (editor, _) => AddUsingToEndOfBlock(editor, expressionStatement),
                                "Add using to end of block.",
                                diagnostic);
                            break;
                    }
                }
            }
            else if (diagnostic.Id == Descriptors.IDISP004DoNotIgnoreCreated.Id &&
                     syntaxRoot is { } &&
                     syntaxRoot.TryFindNodeOrAncestor(diagnostic, out ExpressionStatementSyntax? statement) &&
                     statement.Parent is BlockSyntax)
            {
                context.RegisterCodeFix(
                    "Add using to end of block.",
                    (editor, _) => AddUsingToEndOfBlock(editor, statement),
                    "Add using to end of block.",
                    diagnostic);
            }
            else if (diagnostic.Id == Descriptors.IDISP017PreferUsing.Id &&
                     syntaxRoot?.FindNode(diagnostic.Location.SourceSpan) is InvocationExpressionSyntax invocation &&
                     await CanReplaceWithUsingAsync(context.Document, invocation, context.CancellationToken).ConfigureAwait(false))
            {
                context.RegisterCodeFix(
                    "Replace with using.",
                    (editor, cancellationToken) => ReplaceWithUsing(editor, invocation, cancellationToken),
                    "Replace with using.",
                    diagnostic);
            }
        }
    }

    private static IReadOnlyList<StatementSyntax> StatementsAfter(StatementSyntax statement)
    {
        return statement switch
        {
            { Parent: BlockSyntax { Statements: { } statements } } => statements
                                                                      .Where(s => s.SpanStart > statement.SpanStart)
                                                                      .Where(x => !x.IsKind(SyntaxKind.LocalFunctionStatement))
                                                                      .ToArray(),
            { Parent: SwitchSectionSyntax { Statements: { } statements } } => statements
                                                                              .Where(s => s.SpanStart > statement.SpanStart)
                                                                              .Where(x => !x.IsKind(SyntaxKind.LocalFunctionStatement))
                                                                              .TakeWhile(x => !x.IsKind(SyntaxKind.BreakStatement))
                                                                              .ToArray(),
            _ => throw new InvalidOperationException("Statement is not in a block."),
        };
    }

    private static void RemoveStatements(DocumentEditor editor, IEnumerable<StatementSyntax> statements)
    {
        foreach (var statement in statements)
        {
            editor.RemoveNode(statement);
        }
    }

    private static void AddUsingToEndOfBlock(DocumentEditor editor, LocalDeclarationStatementSyntax statement)
    {
        var statements = StatementsAfter(statement);
        RemoveStatements(editor, statements);
        editor.ReplaceNode(
            statement,
            SyntaxFactory.UsingStatement(
                             declaration: statement.Declaration.WithoutLeadingTrivia(),
                             expression: null,
                             statement: SyntaxFactory.Block(SyntaxFactory.List(statements))
                                                     .WithAdditionalAnnotations(Formatter.Annotation))
                         .WithLeadingTriviaFrom(statement.Declaration));
    }

    private static void AddUsingToEndOfBlock(DocumentEditor editor, ExpressionStatementSyntax statement)
    {
        var statements = StatementsAfter(statement);
        RemoveStatements(editor, statements);

        editor.ReplaceNode(
            statement,
            SyntaxFactory.UsingStatement(
                declaration: null,
                expression: statement.Expression.WithoutLeadingTrivia(),
                statement: SyntaxFactory.Block(SyntaxFactory.List(statements))
                                        .WithAdditionalAnnotations(Formatter.Annotation))
                         .WithLeadingTriviaFrom(statement.Expression));
    }

    private static async Task<bool> CanReplaceWithUsingAsync(Document document, InvocationExpressionSyntax invocation, CancellationToken cancellationToken)
    {
        var semanticModel = await document.GetSemanticModelAsync(cancellationToken).ConfigureAwait(false);
        if (semanticModel is null)
        {
            return false;
        }

        if (TryFindDisposedLocal(invocation, semanticModel, cancellationToken, out _, out var localDeclarationStatement, out var expressionStatement) &&
            expressionStatement.Parent is BlockSyntax { Parent: FinallyClauseSyntax { Parent: TryStatementSyntax tryStatement } } &&
            !tryStatement.Catches.Any())
        {
            // The declaration is moved to the position of the try statement, statements in between would no longer see the local.
            return localDeclarationStatement.Parent is BlockSyntax { Statements: { } statements } &&
                   statements.IndexOf(localDeclarationStatement) is var index &&
                   index >= 0 &&
                   index + 1 < statements.Count &&
                   statements[index + 1] == tryStatement;
        }

        if (TryFindDisposedLocal(invocation, semanticModel, cancellationToken, out _, out localDeclarationStatement, out expressionStatement) &&
            localDeclarationStatement.Parent is BlockSyntax block &&
            block == expressionStatement.Parent)
        {
            return TryFindHoisted(block, localDeclarationStatement, expressionStatement, semanticModel, cancellationToken, out _);
        }

        return true;
    }

    private static bool TryFindDisposedLocal(InvocationExpressionSyntax invocation, SemanticModel semanticModel, CancellationToken cancellationToken, [NotNullWhen(true)] out VariableDeclarationSyntax? declaration, [NotNullWhen(true)] out LocalDeclarationStatementSyntax? localDeclarationStatement, [NotNullWhen(true)] out ExpressionStatementSyntax? expressionStatement)
    {
        if (DisposeCall.MatchAny(invocation, semanticModel, cancellationToken) is { } call &&
            call.FindDisposed(semanticModel, cancellationToken) is { } disposed &&
            semanticModel.TryGetSymbol(disposed, cancellationToken, out ILocalSymbol? local) &&
            local.TrySingleDeclaration(cancellationToken, out declaration) &&
            invocation.TryFirstAncestor(out expressionStatement) &&
            declaration.Parent is LocalDeclarationStatementSyntax statement)
        {
            localDeclarationStatement = statement;
            return true;
        }

        declaration = null;
        localDeclarationStatement = null;
        expressionStatement = null;
        return false;
    }

    private static bool TryFindHoisted(BlockSyntax block, LocalDeclarationStatementSyntax localDeclarationStatement, ExpressionStatementSyntax expressionStatement, SemanticModel semanticModel, CancellationToken cancellationToken, out IReadOnlyList<LocalDeclarationStatementSyntax> hoisted)
    {
        var moved = block.Statements.SkipWhile(x => x != localDeclarationStatement).Skip(1).TakeWhile(x => x != expressionStatement).ToArray();
        var result = new List<LocalDeclarationStatementSyntax>();
        hoisted = result;
        if (moved.Length == 0)
        {
            return true;
        }

        var movedSpan = Microsoft.CodeAnalysis.Text.TextSpan.FromBounds(moved[0].SpanStart, expressionStatement.SpanStart);
        foreach (var after in block.Statements.SkipWhile(x => x != expressionStatement).Skip(1))
        {
            foreach (var identifierName in after.DescendantNodesAndSelf().OfType<IdentifierNameSyntax>())
            {
                if (semanticModel.GetSymbolInfo(identifierName, cancellationToken).Symbol is { } symbol &&
                    symbol is ILocalSymbol or IMethodSymbol { MethodKind: MethodKind.LocalFunction } &&
                    symbol.DeclaringSyntaxReferences.Any(x => movedSpan.Contains(x.Span)))
                {
                    if (symbol is ILocalSymbol local &&
                        local.DeclaringSyntaxReferences.TrySingle(out var reference) &&
                        reference.GetSyntax(cancellationToken) is VariableDeclaratorSyntax { Parent: VariableDeclarationSyntax { Parent: LocalDeclarationStatementSyntax declarationStatement } } &&
                        CanHoist(declarationStatement, semanticModel, cancellationToken))
                    {
                        if (!result.Contains(declarationStatement))
                        {
                            result.Add(declarationStatement);
                        }
                    }
                    else
                    {
                        return false;
                    }
                }
            }
        }

        result.Sort((x, y) => x.SpanStart.CompareTo(y.SpanStart));
        return true;
    }

    private static bool CanHoist(LocalDeclarationStatementSyntax statement, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        if (statement.IsConst ||
            statement.UsingKeyword.IsKind(SyntaxKind.UsingKeyword) ||
            statement.Declaration.Type is RefTypeSyntax ||
            statement.Declaration.Variables.Any(x => x.Initializer?.Value is InitializerExpressionSyntax))
        {
            return false;
        }

        return !statement.Declaration.Type.IsVar ||
               (statement.Declaration.Variables.TrySingle(out var declarator) &&
                semanticModel.GetDeclaredSymbol(declarator, cancellationToken) is ILocalSymbol { Type: { } type } &&
                IsNameable(type));

        static bool IsNameable(ITypeSymbol type)
        {
            return type switch
            {
                IErrorTypeSymbol => false,
                { IsAnonymousType: true } => false,
                IArrayTypeSymbol arrayType => IsNameable(arrayType.ElementType),
                IPointerTypeSymbol pointerType => IsNameable(pointerType.PointedAtType),
                INamedTypeSymbol namedType => namedType.TypeArguments.All(x => IsNameable(x)),
                _ => true,
            };
        }
    }

    private static TypeSyntax HoistedType(LocalDeclarationStatementSyntax statement, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        if (statement.Declaration.Type.IsVar &&
            statement.Declaration.Variables.TrySingle(out var declarator) &&
            semanticModel.GetDeclaredSymbol(declarator, cancellationToken) is ILocalSymbol { Type: { } type })
        {
            return SyntaxFactory.ParseTypeName(type.ToMinimalDisplayString(semanticModel, statement.SpanStart));
        }

        return statement.Declaration.Type.WithoutTrivia();
    }

    private static void ReplaceWithUsing(DocumentEditor editor, InvocationExpressionSyntax invocation, CancellationToken cancellationToken)
    {
        if (TryFindDisposedLocal(invocation, editor.SemanticModel, cancellationToken, out var declaration, out var localDeclarationStatement, out var expressionStatement))
        {
            if (expressionStatement.Parent is BlockSyntax { Parent: FinallyClauseSyntax { Parent: TryStatementSyntax { Block: { } tryBlock } tryStatement } } &&
                !tryStatement.Catches.Any())
            {
                if (declaration.Variables.TrySingle(out var declarator) &&
                    declarator.Initializer?.Value.IsKind(SyntaxKind.NullLiteralExpression) == true &&
                    tryBlock.Statements.TryFirst(out var statement) &&
                    statement is ExpressionStatementSyntax { Expression: AssignmentExpressionSyntax assignment })
                {
                    editor.ReplaceNode(
                        tryStatement,
                        SyntaxFactory.UsingStatement(
                            SyntaxFactory.VariableDeclaration(
                                SyntaxFactory.ParseTypeName("var"),
                                SyntaxFactory.SingletonSeparatedList(
                                    declarator.WithInitializer(SyntaxFactory.EqualsValueClause(assignment.Right)))),
                            null,
                            tryStatement.Block.WithStatements(tryStatement.Block.Statements.RemoveAt(0))));
                    editor.RemoveNode(localDeclarationStatement);
                }
                else
                {
                    editor.ReplaceNode(
                        tryStatement,
                        SyntaxFactory.UsingStatement(
                            declaration.WithoutTrailingTrivia(),
                            null,
                            tryBlock));
                    editor.RemoveNode(localDeclarationStatement);
                }
            }
            else if (localDeclarationStatement.Parent is BlockSyntax block &&
                     block == expressionStatement.Parent &&
                     TryFindHoisted(block, localDeclarationStatement, expressionStatement, editor.SemanticModel, cancellationToken, out var hoisted))
            {
                var statements = new List<StatementSyntax>();
                foreach (var statement in block.Statements.SkipWhile(x => x != localDeclarationStatement).Skip(1))
                {
                    editor.RemoveNode(statement);
                    if (statement == expressionStatement)
                    {
                        break;
                    }

                    if (statement is LocalDeclarationStatementSyntax hoistedStatement &&
                        hoisted.Contains(hoistedStatement))
                    {
                        foreach (var variable in hoistedStatement.Declaration.Variables)
                        {
                            if (variable.Initializer is { Value: { } value })
                            {
                                statements.Add(
                                    SyntaxFactory.ExpressionStatement(
                                        SyntaxFactory.AssignmentExpression(
                                            SyntaxKind.SimpleAssignmentExpression,
                                            SyntaxFactory.IdentifierName(variable.Identifier.WithoutTrivia()),
                                            value.WithoutTrivia())));
                            }
                        }
                    }
                    else
                    {
                        statements.Add(statement);
                    }
                }

                if (hoisted.Count > 0)
                {
                    editor.InsertBefore(
                        localDeclarationStatement,
                        hoisted.Select(x => SyntaxFactory.LocalDeclarationStatement(
                                                             SyntaxFactory.VariableDeclaration(
                                                                 HoistedType(x, editor.SemanticModel, cancellationToken),
                                                                 SyntaxFactory.SeparatedList(x.Declaration.Variables.Select(v => SyntaxFactory.VariableDeclarator(v.Identifier.WithoutTrivia())))))
                                                         .WithAdditionalAnnotations(Formatter.Annotation)));
                }

                editor.ReplaceNode(
                    localDeclarationStatement,
                    SyntaxFactory.UsingStatement(
                        declaration.WithoutTrailingTrivia(),
                        null,
                        SyntaxFactory.Block(statements).WithAdditionalAnnotations(Formatter.Annotation)));
            }
        }
    }
}
