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
    private const string TaskAsyncEnumerableExtensions = "System.Threading.Tasks.TaskAsyncEnumerableExtensions";

    public override ImmutableArray<string> FixableDiagnosticIds { get; } = ImmutableArray.Create(
        Descriptors.IDISP001DisposeCreated.Id,
        Descriptors.IDISP004DoNotIgnoreCreated.Id,
        Descriptors.IDISP017PreferUsing.Id);

    protected override DocumentEditorFixAllProvider FixAllProvider() => DocumentEditorFixAllProvider.Solution;

    protected override async Task RegisterCodeFixesAsync(DocumentEditorCodeFixContext context)
    {
        var syntaxRoot = await context.Document.GetSyntaxRootAsync(context.CancellationToken)
                                      .ConfigureAwait(false);
        var semanticModel = await context.Document.GetSemanticModelAsync(context.CancellationToken)
                                         .ConfigureAwait(false);

        foreach (var diagnostic in context.Diagnostics)
        {
            if (diagnostic.Id == Descriptors.IDISP001DisposeCreated.Id)
            {
                if (syntaxRoot?.FindNode(diagnostic.Location.SourceSpan) is ArgumentSyntax argument &&
                    argument is { Parent: ArgumentListSyntax { Parent: InvocationExpressionSyntax { Parent: IfStatementSyntax { Statement: BlockSyntax ifBlock } ifStatement } } })
                {
                    if (!CanAddUsingInIfBlock(argument, ifStatement, semanticModel, context.CancellationToken))
                    {
                        continue;
                    }

                    if (!TryGetAwaitKeyword(argument.Expression, argument.Expression, semanticModel, context.CancellationToken, out var awaitKeyword))
                    {
                        continue;
                    }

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
                                        x.WithAdditionalAnnotations(Formatter.Annotation))
                                                 .WithAwaitKeyword(awaitKeyword))),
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
                                        x.WithAdditionalAnnotations(Formatter.Annotation))
                                                 .WithAwaitKeyword(awaitKeyword))),
                            "Add using to end of block.",
                            diagnostic);
                    }
                }
                else if (syntaxRoot is { } &&
                         syntaxRoot.TryFindNodeOrAncestor(diagnostic, out StatementSyntax? statement) &&
                         IsResource(diagnostic, statement) &&
                         !IsNotDisposable(statement, semanticModel, context.CancellationToken) &&
                         TryGetAwaitKeyword(statement, DisposedExpression(statement), semanticModel, context.CancellationToken, out var awaitKeyword))
                {
                    switch (statement)
                    {
                        case LocalDeclarationStatementSyntax { Declaration: { }, Parent: BlockSyntax _ } localDeclaration
                            when CanBeUsingLocal(localDeclaration, semanticModel, context.CancellationToken):
                            if (!IsJumpedOver(localDeclaration, semanticModel, context.CancellationToken))
                            {
                                context.RegisterCodeFix(
                                    "using",
                                    (editor, _) => editor.ReplaceNode(
                                        localDeclaration,
                                        x => UsingDeclaration(x, awaitKeyword)),
                                    "using",
                                    diagnostic);
                            }

                            if (CanAddUsingToEndOfBlock(localDeclaration, semanticModel, context.CancellationToken))
                            {
                                context.RegisterCodeFix(
                                    "Add using to end of block.",
                                    (editor, cancellationToken) => AddUsingToEndOfBlock(editor, localDeclaration, awaitKeyword, cancellationToken),
                                    "Add using to end of block.",
                                    diagnostic);
                            }

                            break;
                        case LocalDeclarationStatementSyntax { Declaration: { }, Parent: GlobalStatementSyntax _ } localDeclaration
                            when CanBeUsingLocal(localDeclaration, semanticModel, context.CancellationToken):
                            if (!IsJumpedOver(localDeclaration, semanticModel, context.CancellationToken))
                            {
                                context.RegisterCodeFix(
                                    "using",
                                    (editor, _) => editor.ReplaceNode(
                                        localDeclaration,
                                        x => UsingDeclaration(x, awaitKeyword)),
                                    "using",
                                    diagnostic);
                            }

                            if (CanAddUsingToEndOfBlock(localDeclaration, semanticModel, context.CancellationToken))
                            {
                                context.RegisterCodeFix(
                                    "Add using to end of block.",
                                    (editor, cancellationToken) => AddUsingToEndOfBlock(editor, localDeclaration, awaitKeyword, cancellationToken),
                                    "Add using to end of block.",
                                    diagnostic);
                            }

                            break;
                        case LocalDeclarationStatementSyntax { Declaration: { }, Parent: SwitchSectionSyntax _ } localDeclaration
                            when CanBeUsingLocal(localDeclaration, semanticModel, context.CancellationToken) &&
                                 CanAddUsingToEndOfBlock(localDeclaration, semanticModel, context.CancellationToken):
                            context.RegisterCodeFix(
                                "Add using to end of block.",
                                (editor, cancellationToken) => AddUsingToEndOfBlock(editor, localDeclaration, awaitKeyword, cancellationToken),
                                "Add using to end of block.",
                                diagnostic);
                            break;
                        case ExpressionStatementSyntax { Parent: BlockSyntax or GlobalStatementSyntax } expressionStatement
                            when CanAddUsingToEndOfBlock(expressionStatement, semanticModel, context.CancellationToken):
                            context.RegisterCodeFix(
                                "Add using to end of block.",
                                (editor, cancellationToken) => AddUsingToEndOfBlock(editor, expressionStatement, awaitKeyword, cancellationToken),
                                "Add using to end of block.",
                                diagnostic);
                            break;
                    }
                }
            }
            else if (diagnostic.Id == Descriptors.IDISP004DoNotIgnoreCreated.Id &&
                     syntaxRoot is { } &&
                     IgnoredCreation.TryFindStatement(syntaxRoot, diagnostic, out var statement) &&
                     statement.Parent is BlockSyntax or GlobalStatementSyntax &&
                     IgnoredCreation.IsDisposableStatement(statement, semanticModel, context.CancellationToken) &&
                     CanAddUsingToEndOfBlock(statement, semanticModel, context.CancellationToken) &&
                     TryGetAwaitKeyword(statement, statement.Expression, semanticModel, context.CancellationToken, out var awaitKeyword))
            {
                context.RegisterCodeFix(
                    "Add using to end of block.",
                    (editor, cancellationToken) => AddUsingToEndOfBlock(editor, statement, awaitKeyword, cancellationToken),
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

    private static LocalDeclarationStatementSyntax UsingDeclaration(LocalDeclarationStatementSyntax declaration, SyntaxToken awaitKeyword)
    {
        var leadingTrivia = declaration.Declaration.GetLeadingTrivia();
        var usingKeyword = SyntaxFactory.Token(SyntaxKind.UsingKeyword);
        if (awaitKeyword.IsKind(SyntaxKind.AwaitKeyword))
        {
            return declaration.WithAwaitKeyword(awaitKeyword.WithLeadingTrivia(leadingTrivia).WithTrailingTrivia(SyntaxFactory.Space))
                              .WithUsingKeyword(usingKeyword)
                              .WithDeclaration(declaration.Declaration.WithLeadingTrivia(SyntaxFactory.TriviaList()));
        }

        return declaration.WithUsingKeyword(usingKeyword.WithLeadingTrivia(leadingTrivia))
                          .WithDeclaration(declaration.Declaration.WithLeadingTrivia(SyntaxFactory.TriviaList()));
    }

    private static ExpressionSyntax? DisposedExpression(StatementSyntax statement)
    {
        return statement switch
        {
            LocalDeclarationStatementSyntax { Declaration.Type: { } type } => type,
            ExpressionStatementSyntax { Expression: { } expression } => expression,
            _ => null,
        };
    }

    // The using statement disposes the value of the declaration or of the assignment. The diagnostic can also be about an argument, or about an assignment in a lambda, which it would not dispose.
    // It would also dispose a value that stream ??= File.OpenRead(path) does not replace, and that the caller can own.
    private static bool IsResource(Diagnostic diagnostic, StatementSyntax statement)
    {
        return statement switch
        {
            LocalDeclarationStatementSyntax { Declaration: { } declaration } => declaration.Span == diagnostic.Location.SourceSpan,
            ExpressionStatementSyntax { Expression: { } expression } => LocalFlow.Assignments(expression).Any(x => x.Span == diagnostic.Location.SourceSpan && !x.IsKind(SyntaxKind.CoalesceAssignmentExpression)),
            _ => false,
        };
    }

    // A tuple, a nullable tuple or object is not disposable: the diagnostic is about the created elements of a tuple or about the created value, and using on such a local does not compile.
    private static bool IsNotDisposable(StatementSyntax statement, SemanticModel? semanticModel, CancellationToken cancellationToken)
    {
        // A deconstruction such as var (a, b) = ... cannot be the resource of a using statement.
        return statement is ExpressionStatementSyntax { Expression: AssignmentExpressionSyntax { Left: TupleExpressionSyntax or DeclarationExpressionSyntax } } ||
               (semanticModel is { } &&
                DisposedExpression(statement) is { } disposed &&
                IsNotDisposable(semanticModel.GetTypeInfo(disposed, cancellationToken).Type, semanticModel.Compilation));
    }

    private static bool IsNotDisposable(ITypeSymbol? type, Compilation compilation)
    {
        return type is { } and not (IErrorTypeSymbol or IDynamicTypeSymbol or ITypeParameterSymbol) &&
               !Disposable.IsAssignableFrom(type, compilation);
    }

    // A value of a type that implements only IAsyncDisposable needs await using, which is only possible in an async function.
    private static bool TryGetAwaitKeyword(SyntaxNode location, ExpressionSyntax? disposed, SemanticModel? semanticModel, CancellationToken cancellationToken, out SyntaxToken awaitKeyword)
    {
        awaitKeyword = default;
        if (semanticModel is null ||
            disposed is null ||
            semanticModel.GetTypeInfo(disposed, cancellationToken).Type is not { } type ||
            !Disposable.IsAsyncOnly(type, semanticModel.Compilation))
        {
            return true;
        }

        if (IsInAsyncFunction(location))
        {
            awaitKeyword = SyntaxFactory.Token(SyntaxKind.AwaitKeyword);
            return true;
        }

        return false;

        static bool IsInAsyncFunction(SyntaxNode node)
        {
            foreach (var ancestor in node.Ancestors())
            {
                switch (ancestor)
                {
                    case LockStatementSyntax:
                        return false;
                    case AnonymousFunctionExpressionSyntax function:
                        return function.AsyncKeyword.IsKind(SyntaxKind.AsyncKeyword);
                    case LocalFunctionStatementSyntax function:
                        return function.Modifiers.Any(SyntaxKind.AsyncKeyword);
                    case MethodDeclarationSyntax method:
                        return method.Modifiers.Any(SyntaxKind.AsyncKeyword);
                    case GlobalStatementSyntax:
                        return true;
                    case AccessorDeclarationSyntax:
                    case MemberDeclarationSyntax:
                        return false;
                }
            }

            return false;
        }
    }

    private static bool CanAddUsingToEndOfBlock(StatementSyntax statement, SemanticModel? semanticModel, CancellationToken cancellationToken)
    {
        return semanticModel is { } &&
               TryGetStatementsAfter(statement, semanticModel, cancellationToken, out _) &&
               !(statement is ExpressionStatementSyntax { Expression: { } expression } && IsUsedLater(expression));

        // An assignment gives the value to a local that can be declared outside the block and used after it.
        bool IsUsedLater(ExpressionSyntax expression)
        {
            return LocalFlow.IsAssignedToMember(expression, semanticModel, cancellationToken) ||
                   LocalFlow.Assigned(expression, semanticModel, cancellationToken)
                            .Any(x => LocalFlow.IsReadOutside(x, statement, semanticModel, cancellationToken) ||
                                      LocalFlow.IsHandedOff(x, statement, semanticModel, cancellationToken));
        }
    }

    // The local of a using statement or declaration is read-only, and its value is disposed at the end of the block.
    private static bool CanBeUsingLocal(LocalDeclarationStatementSyntax statement, SemanticModel? semanticModel, CancellationToken cancellationToken)
    {
        return semanticModel is { } &&
               statement.Declaration.Variables.All(x => semanticModel.GetDeclaredSymbol(x, cancellationToken) is { } local &&
                                                        !LocalFlow.IsWritten(local, StatementsAfter(statement).Scope, semanticModel, cancellationToken) &&
                                                        !LocalFlow.IsHandedOff(local, statement, semanticModel, cancellationToken));
    }

    // The using statement disposes the value at the end of the block, so the value must not be used later. Assigning the subject of a using statement is warning CS0728.
    private static bool CanAddUsingInIfBlock(ArgumentSyntax argument, IfStatementSyntax ifStatement, SemanticModel? semanticModel, CancellationToken cancellationToken)
    {
        return semanticModel is { } &&
               semanticModel.TryGetSymbol(argument.Expression, cancellationToken, out var symbol) &&
               !IsNotDisposable(semanticModel.GetTypeInfo(argument.Expression, cancellationToken).Type, semanticModel.Compilation) &&
               !LocalFlow.IsWritten(symbol, ifStatement.Statement, semanticModel, cancellationToken) &&
               !LocalFlow.IsReadAfter(symbol, ifStatement, semanticModel, cancellationToken) &&
               !(ifStatement.Statement is BlockSyntax { Statements: { Count: > 0 } statements } &&
                 LocalFlow.IsHandedOff(symbol, statements[0], semanticModel, cancellationToken));
    }

    // A goto cannot jump over a using declaration, forward to a label after it (CS8648) or backward to a label before it (CS8649).
    private static bool IsJumpedOver(StatementSyntax statement, SemanticModel? semanticModel, CancellationToken cancellationToken)
    {
        if (semanticModel is null)
        {
            return false;
        }

        var (scope, candidates) = StatementsAfter(statement);
        var labelsAfter = new HashSet<ISymbol>(SymbolEqualityComparer.Default);
        foreach (var labeledStatement in candidates.SelectMany(x => x.DescendantNodesAndSelf().OfType<LabeledStatementSyntax>()))
        {
            if (semanticModel.GetDeclaredSymbol(labeledStatement, cancellationToken) is { } label)
            {
                labelsAfter.Add(label);
            }
        }

        var labelsBefore = new HashSet<ISymbol>(SymbolEqualityComparer.Default);
        foreach (var labeledStatement in scope.DescendantNodes().OfType<LabeledStatementSyntax>().Where(x => x.SpanStart < statement.SpanStart))
        {
            if (semanticModel.GetDeclaredSymbol(labeledStatement, cancellationToken) is { } label)
            {
                labelsBefore.Add(label);
            }
        }

        return (labelsAfter.Count > 0 || labelsBefore.Count > 0) &&
               scope.DescendantNodes()
                    .OfType<GotoStatementSyntax>()
                    .Any(x => x.Expression is { } expression &&
                              semanticModel.GetSymbolInfo(expression, cancellationToken).Symbol is { } target &&
                              (x.SpanStart < statement.SpanStart ? labelsAfter : labelsBefore).Contains(target));
    }

    private static (SyntaxNode Scope, StatementSyntax[] Candidates) StatementsAfter(StatementSyntax statement)
    {
        return statement switch
        {
            { Parent: BlockSyntax { Statements: { } statements } block } => ((SyntaxNode)block, statements.Where(s => s.SpanStart > statement.SpanStart).ToArray()),
            { Parent: SwitchSectionSyntax { Statements: { } statements, Parent: { } switchStatement } } => (switchStatement, statements
                                                                                                                             .Where(s => s.SpanStart > statement.SpanStart)
                                                                                                                             .TakeWhile(x => !x.IsKind(SyntaxKind.BreakStatement))
                                                                                                                             .ToArray()),

            // Top-level statements run in order like the statements of a block, each in its own GlobalStatementSyntax.
            { Parent: GlobalStatementSyntax { Parent: CompilationUnitSyntax { Members: { } members } compilationUnit } } => (compilationUnit, members
                                                                                                                             .OfType<GlobalStatementSyntax>()
                                                                                                                             .Select(x => x.Statement)
                                                                                                                             .Where(s => s.SpanStart > statement.SpanStart)
                                                                                                                             .ToArray()),
            _ => throw new InvalidOperationException("Statement is not in a block."),
        };
    }

    private static bool TryGetStatementsAfter(StatementSyntax statement, SemanticModel semanticModel, CancellationToken cancellationToken, out IReadOnlyList<StatementSyntax> result)
    {
        var (scope, candidates) = StatementsAfter(statement);

        // Local functions stay outside the using block unless they use a local that is moved into it, directly or through another moved local function.
        var moved = candidates.Where(x => !x.IsKind(SyntaxKind.LocalFunctionStatement)).ToList();
        var declared = new HashSet<ISymbol>(SymbolEqualityComparer.Default);
        AddDeclared(statement);
        foreach (var movedStatement in moved)
        {
            AddDeclared(movedStatement);
        }

        var localFunctions = candidates.OfType<LocalFunctionStatementSyntax>().ToList();
        var changed = true;
        while (changed)
        {
            changed = false;
            foreach (var localFunction in localFunctions.ToArray())
            {
                if (localFunction.DescendantNodes().OfType<IdentifierNameSyntax>().Any(x => IsDeclared(x)))
                {
                    localFunctions.Remove(localFunction);
                    moved.Add(localFunction);
                    AddDeclared(localFunction);
                    changed = true;
                }
            }
        }

        result = candidates.Where(x => moved.Contains(x)).ToArray();

        // A use of a moved symbol that stays outside the using block, such as a goto to a moved label, would no longer compile.
        var insideSpans = moved.Select(x => x.FullSpan).Append(statement.FullSpan).ToArray();
        return !scope.DescendantNodes()
                     .OfType<IdentifierNameSyntax>()
                     .Any(x => !insideSpans.Any(span => span.Contains(x.Span)) && IsDeclared(x));

        void AddDeclared(SyntaxNode node)
        {
            foreach (var descendant in node.DescendantNodesAndSelf())
            {
                if (semanticModel.GetDeclaredSymbol(descendant, cancellationToken) is (ILocalSymbol or ILabelSymbol or IMethodSymbol { MethodKind: MethodKind.LocalFunction }) and var symbol)
                {
                    declared.Add(symbol);
                }
            }
        }

        bool IsDeclared(IdentifierNameSyntax identifierName)
        {
            return semanticModel.GetSymbolInfo(identifierName, cancellationToken).Symbol is { } symbol &&
                   declared.Contains(symbol.OriginalDefinition);
        }
    }

    private static void AddUsingToEndOfBlock(DocumentEditor editor, LocalDeclarationStatementSyntax statement, SyntaxToken awaitKeyword, CancellationToken cancellationToken)
    {
        AddUsingToEndOfBlock(
            editor,
            statement,
            (current, block) => current is LocalDeclarationStatementSyntax { Declaration: { } declaration }
                ? SyntaxFactory.UsingStatement(
                                   declaration: declaration.WithoutLeadingTrivia(),
                                   expression: null,
                                   statement: block)
                               .WithAwaitKeyword(awaitKeyword)
                               .WithLeadingTriviaFrom(declaration)
                : current,
            cancellationToken);
    }

    private static void AddUsingToEndOfBlock(DocumentEditor editor, ExpressionStatementSyntax statement, SyntaxToken awaitKeyword, CancellationToken cancellationToken)
    {
        AddUsingToEndOfBlock(
            editor,
            statement,
            (current, block) => current is ExpressionStatementSyntax { Expression: { } expression }
                ? SyntaxFactory.UsingStatement(
                                   declaration: null,
                                   expression: expression.WithoutLeadingTrivia(),
                                   statement: block)
                               .WithAwaitKeyword(awaitKeyword)
                               .WithLeadingTriviaFrom(expression)
                : current,
            cancellationToken);
    }

    // With Fix All, several fixes share the editor and a statement moved by one fix can be the subject of another.
    // Each fix therefore replaces the enclosing scope and works on the current version of its statements, so that the fixes nest in any order.
    private static void AddUsingToEndOfBlock(DocumentEditor editor, StatementSyntax statement, Func<StatementSyntax, BlockSyntax, StatementSyntax> createUsing, CancellationToken cancellationToken)
    {
        _ = TryGetStatementsAfter(statement, editor.SemanticModel, cancellationToken, out var statements);
        var scope = statement.Parent is GlobalStatementSyntax { Parent: { } compilationUnit } ? compilationUnit : statement.Parent;
        if (scope is null)
        {
            return;
        }

        editor.TrackNode(statement);
        foreach (var movedStatement in statements)
        {
            editor.TrackNode(movedStatement);
        }

        editor.ReplaceNode(
            scope,
            (current, _) =>
            {
                if (current.GetCurrentNode(statement) is not { } currentStatement ||
                    Item(currentStatement).Parent is not { } container)
                {
                    return current;
                }

                var moved = statements.Select(x => current.GetCurrentNode(x))
                                      .OfType<StatementSyntax>()
                                      .Where(x => Item(x).Parent == container)
                                      .ToArray();
                var movedItems = moved.Select(Item).ToArray();
                SplitClosingDirectives(container, movedItems, out var movedTrivia, out var keptTrivia);
                var usingBlock = SyntaxFactory.Block(SyntaxFactory.List(moved));
                usingBlock = usingBlock.WithCloseBraceToken(usingBlock.CloseBraceToken.WithLeadingTrivia(movedTrivia));
                var usingStatement = currentStatement.CopyAnnotationsTo(
                    createUsing(
                        currentStatement,
                        usingBlock.WithAdditionalAnnotations(Formatter.Annotation)));
                var replacement = Item(currentStatement) is GlobalStatementSyntax globalStatement
                    ? globalStatement.WithStatement(usingStatement)
                    : (SyntaxNode)usingStatement;
                SyntaxNode newContainer = container switch
                {
                    BlockSyntax block => block.WithStatements(SyntaxFactory.List(Update(block.Statements)))
                                              .WithCloseBraceToken(block.CloseBraceToken.WithLeadingTrivia(keptTrivia)),
                    SwitchSectionSyntax switchSection => switchSection.WithStatements(SyntaxFactory.List(Update(switchSection.Statements))),
                    CompilationUnitSyntax compilationUnit => compilationUnit.WithMembers(SyntaxFactory.List(Update(compilationUnit.Members)))
                                                                            .WithEndOfFileToken(compilationUnit.EndOfFileToken.WithLeadingTrivia(keptTrivia)),
                    _ => container,
                };

                return container == current
                    ? newContainer
                    : current.ReplaceNode(container, newContainer);

                IEnumerable<T> Update<T>(SyntaxList<T> items)
                    where T : SyntaxNode
                {
                    foreach (var item in items)
                    {
                        if (item == Item(currentStatement))
                        {
                            yield return (T)replacement;
                        }
                        else if (!movedItems.Contains(item))
                        {
                            yield return item;
                        }
                    }
                }
            });

        static SyntaxNode Item(StatementSyntax statement) => statement.Parent is GlobalStatementSyntax globalStatement ? globalStatement : statement;
    }

    // The moved statements can open a #region or #if that is closed in the leading trivia of the token closing the container.
    // The closing directives then move into the using block with them, so that the directives stay balanced.
    private static void SplitClosingDirectives(SyntaxNode container, SyntaxNode[] movedItems, out SyntaxTriviaList movedTrivia, out SyntaxTriviaList keptTrivia)
    {
        var closingToken = container switch
        {
            BlockSyntax block => block.CloseBraceToken,
            CompilationUnitSyntax compilationUnit => compilationUnit.EndOfFileToken,
            _ => default,
        };
        movedTrivia = SyntaxTriviaList.Empty;
        keptTrivia = closingToken.LeadingTrivia;
        if (movedItems.Length == 0 ||
            closingToken.IsKind(SyntaxKind.None) ||
            movedItems[movedItems.Length - 1].GetLastToken().GetNextToken(includeZeroWidth: true) != closingToken ||
            OpenedDirectives(movedItems) <= 0)
        {
            return;
        }

        var count = keptTrivia.Count;
        while (count > 0 &&
               !keptTrivia[count - 1].IsDirective)
        {
            count--;
        }

        // The directives can also be closed after the container, they then stay where they are.
        if (count == 0)
        {
            return;
        }

        movedTrivia = SyntaxFactory.TriviaList(keptTrivia.Take(count));
        keptTrivia = SyntaxFactory.TriviaList(keptTrivia.Skip(count));

        // A directive at the end of the file can lack its end of line, and the close brace that follows must not join its line.
        if (!movedTrivia.Last().ToFullString().EndsWith("\n", StringComparison.Ordinal))
        {
            movedTrivia = movedTrivia.Add(EndOfLine(container));
        }

        static int OpenedDirectives(SyntaxNode[] items) => items.SelectMany(x => x.DescendantTrivia())
                                                                .Sum(x => x.Kind() switch
                                                                {
                                                                    SyntaxKind.RegionDirectiveTrivia or SyntaxKind.IfDirectiveTrivia => 1,
                                                                    SyntaxKind.EndRegionDirectiveTrivia or SyntaxKind.EndIfDirectiveTrivia => -1,
                                                                    _ => 0,
                                                                });
    }

    private static async Task<bool> CanReplaceWithUsingAsync(Document document, InvocationExpressionSyntax invocation, CancellationToken cancellationToken)
    {
        var semanticModel = await document.GetSemanticModelAsync(cancellationToken).ConfigureAwait(false);
        if (semanticModel is null)
        {
            return false;
        }

        if (DisposeCall.FindConfigureAwait(invocation, semanticModel, cancellationToken) is { } configureAwait &&
            ConfiguredUsingExpression(invocation, configureAwait) is var configured &&
            !BindsConfigureAwait(configured, invocation, semanticModel, cancellationToken) &&
            semanticModel.Compilation.GetTypeByMetadataName(TaskAsyncEnumerableExtensions) is null)
        {
            return false;
        }

        // When only the declaration or only the dispose call is in an #if, the value is not disposed the same way in all configurations.
        if (TryFindDisposedLocal(invocation, semanticModel, cancellationToken, out _, out var disposedDeclaration, out var disposeStatement) &&
            !HasBalancedConditions(disposedDeclaration, disposeStatement))
        {
            return false;
        }

        // The using would also dispose the other locals of the declaration and end their scope.
        if (TryFindDisposedLocal(invocation, semanticModel, cancellationToken, out var declaration, out _, out _) &&
            declaration.Variables.Count > 1)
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
            localDeclarationStatement.Parent == expressionStatement.Parent &&
            TrySiblingStatements(localDeclarationStatement.Parent, out var siblings))
        {
            return TryFindHoisted(siblings, localDeclarationStatement, expressionStatement, semanticModel, cancellationToken, out _);
        }

        // Top-level statements are not in a block, ReplaceWithUsing does not handle them.
        if (localDeclarationStatement?.Parent is GlobalStatementSyntax)
        {
            return false;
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

    private static bool TrySiblingStatements(SyntaxNode? container, out SyntaxList<StatementSyntax> statements)
    {
        switch (container)
        {
            case BlockSyntax block:
                statements = block.Statements;
                return true;
            case SwitchSectionSyntax switchSection:
                statements = switchSection.Statements;
                return true;
            default:
                statements = default;
                return false;
        }
    }

    private static bool TryFindHoisted(SyntaxList<StatementSyntax> statements, LocalDeclarationStatementSyntax localDeclarationStatement, ExpressionStatementSyntax expressionStatement, SemanticModel semanticModel, CancellationToken cancellationToken, out IReadOnlyList<LocalDeclarationStatementSyntax> hoisted)
    {
        var moved = statements.SkipWhile(x => x != localDeclarationStatement).Skip(1).TakeWhile(x => x != expressionStatement).ToArray();
        var result = new List<LocalDeclarationStatementSyntax>();
        hoisted = result;

        // The using statement ends the scope of the local, a local function after the dispose may still use it.
        if (StatementsAfter().Any(x => UsesDeclaredLocal(x)))
        {
            return false;
        }

        if (moved.Length == 0)
        {
            return true;
        }

        var movedSpan = Microsoft.CodeAnalysis.Text.TextSpan.FromBounds(moved[0].SpanStart, expressionStatement.SpanStart);
        foreach (var after in StatementsAfter())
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

        bool UsesDeclaredLocal(StatementSyntax statement)
        {
            return statement.DescendantNodesAndSelf()
                            .OfType<IdentifierNameSyntax>()
                            .Any(x => semanticModel.GetSymbolInfo(x, cancellationToken).Symbol is ILocalSymbol local &&
                                      local.DeclaringSyntaxReferences.Any(r => localDeclarationStatement.Span.Contains(r.Span)));
        }

        // The scope of a local declared in a switch section is the whole switch block, other sections can use it.
        IEnumerable<StatementSyntax> StatementsAfter()
        {
            return localDeclarationStatement.Parent is SwitchSectionSyntax { Parent: SwitchStatementSyntax switchStatement }
                ? switchStatement.Sections.SelectMany(x => x.Statements).Where(x => x.SpanStart < localDeclarationStatement.SpanStart || x.SpanStart > expressionStatement.SpanStart)
                : statements.SkipWhile(x => x != expressionStatement).Skip(1);
        }
    }

    private static bool CanHoist(LocalDeclarationStatementSyntax statement, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        if (statement.IsConst ||
            statement.UsingKeyword.IsKind(SyntaxKind.UsingKeyword) ||
            statement.Declaration.Type is RefTypeSyntax ||
            statement.Declaration.Variables.Any(x => x.Initializer?.Value is InitializerExpressionSyntax) ||
            statement.Declaration.Variables.Any(x => IsRefLike(x)))
        {
            return false;
        }

        return !statement.Declaration.Type.IsVar ||
               (statement.Declaration.Variables.TrySingle(out var declarator) &&
                semanticModel.GetDeclaredSymbol(declarator, cancellationToken) is ILocalSymbol { Type: { } type } &&
                IsNameable(type));

        // A ref struct declared without an initializer has a different safe-to-escape scope than the initializer, assigning it later may not compile.
        bool IsRefLike(VariableDeclaratorSyntax declarator) => semanticModel.GetDeclaredSymbol(declarator, cancellationToken) is ILocalSymbol { Type.IsRefLikeType: true };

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
            semanticModel.GetDeclaredSymbol(declarator, cancellationToken) is ILocalSymbol { Type: { } type } local)
        {
            // A var local is always nullable-annotated, the explicit type follows the null state of the initializer and of the other writes as the IDE does.
            if (type is { IsReferenceType: true, NullableAnnotation: NullableAnnotation.Annotated } &&
                declarator.Initializer is { Value: { } value } &&
                IsNotNull(value) &&
                LocalScope(statement) is { } scope &&
                scope.DescendantNodes().All(x => IsNotNullWrite(x, local)))
            {
                type = type.WithNullableAnnotation(NullableAnnotation.NotAnnotated);
            }

            return SyntaxFactory.ParseTypeName(type.ToMinimalDisplayString(semanticModel, statement.SpanStart));
        }

        return statement.Declaration.Type.WithoutTrivia();

        // A local declared in a switch section is in scope in the other sections too.
        static SyntaxNode? LocalScope(LocalDeclarationStatementSyntax statement) => statement.Parent is SwitchSectionSyntax { Parent: { } switchStatement }
            ? switchStatement
            : statement.Parent;

        bool IsNotNull(ExpressionSyntax expression) => semanticModel.GetTypeInfo(expression, cancellationToken).Nullability.FlowState == NullableFlowState.NotNull;

        bool IsLocal(ExpressionSyntax expression, ILocalSymbol candidate) => expression is IdentifierNameSyntax identifier &&
                                                                             identifier.Identifier.ValueText == candidate.Name &&
                                                                             SymbolEqualityComparer.Default.Equals(semanticModel.GetSymbolInfo(identifier, cancellationToken).Symbol, candidate);

        bool IsNotNullWrite(SyntaxNode node, ILocalSymbol candidate)
        {
            return node switch
            {
                AssignmentExpressionSyntax { Left: { } left, Right: { } right } assignment when IsLocal(left, candidate)
                    => !assignment.IsKind(SyntaxKind.SimpleAssignmentExpression) || IsNotNull(right),

                // The null state of a deconstructed element is not followed, the local stays nullable.
                AssignmentExpressionSyntax { Left: TupleExpressionSyntax left }
                    => !left.DescendantNodes().OfType<IdentifierNameSyntax>().Any(x => IsLocal(x, candidate)),
                ArgumentSyntax { Expression: { } expression } argument when !argument.RefKindKeyword.IsKind(SyntaxKind.None)
                    => !IsLocal(expression, candidate),
                _ => true,
            };
        }
    }

    private static void ReplaceWithUsing(DocumentEditor editor, InvocationExpressionSyntax invocation, CancellationToken cancellationToken)
    {
        if (TryFindDisposedLocal(invocation, editor.SemanticModel, cancellationToken, out _, out var localDeclarationStatement, out var expressionStatement))
        {
            var awaitKeyword = DisposeCall.MatchDisposeAsync(invocation, editor.SemanticModel, cancellationToken) is { }
                ? SyntaxFactory.Token(SyntaxKind.AwaitKeyword)
                : default;

            // With ConfigureAwait, the local stays declared and the using statement disposes the configured local, as the call did.
            var configured = DisposeCall.FindConfigureAwait(invocation, editor.SemanticModel, cancellationToken) is { } configureAwait
                ? ConfiguredUsingExpression(invocation, configureAwait)
                : null;
            if (configured is not null &&
                !BindsConfigureAwait(configured, invocation, editor.SemanticModel, cancellationToken))
            {
                editor.AddUsing(SyntaxFactory.UsingDirective(SyntaxFactory.ParseName("System.Threading.Tasks")));
            }

            if (expressionStatement.Parent is BlockSyntax { Parent: FinallyClauseSyntax { Parent: TryStatementSyntax tryStatement } } &&
                !tryStatement.Catches.Any())
            {
                ReplaceTryFinallyWithUsing(editor, localDeclarationStatement, tryStatement, awaitKeyword, configured);
            }
            else if (localDeclarationStatement.Parent == expressionStatement.Parent &&
                     TrySiblingStatements(localDeclarationStatement.Parent, out var siblings) &&
                     TryFindHoisted(siblings, localDeclarationStatement, expressionStatement, editor.SemanticModel, cancellationToken, out var hoisted))
            {
                ReplaceSiblingsWithUsing(
                    editor,
                    localDeclarationStatement,
                    expressionStatement,
                    hoisted.Select(x => (x, HoistedType(x, editor.SemanticModel, cancellationToken))).ToArray(),
                    awaitKeyword,
                    configured);
            }
        }
    }

    private static void ReplaceTryFinallyWithUsing(DocumentEditor editor, LocalDeclarationStatementSyntax localDeclarationStatement, TryStatementSyntax tryStatement, SyntaxToken awaitKeyword, ExpressionSyntax? configured)
    {
        var endOfLine = EndOfLine(localDeclarationStatement);
        ReplaceStatements(
            editor,
            localDeclarationStatement,
            tryStatement,
            (statements, first, last) =>
            {
                // The fix is only offered when the try statement follows the declaration, and a fix of another local does not separate them.
                if (statements[first] is not LocalDeclarationStatementSyntax { Declaration: { } declaration } currentDeclaration ||
                    statements[last] is not TryStatementSyntax { Block: { } body } currentTry ||
                    last != first + 1)
                {
                    return null;
                }

                // The comments and directives before the body go before the using statement, or into it when they can contain disabled code that uses the local.
                var before = Lines(
                    endOfLine,
                    currentTry.TryKeyword.LeadingTrivia,
                    currentTry.TryKeyword.TrailingTrivia,
                    body.OpenBraceToken.LeadingTrivia);
                if (declaration.Variables.TrySingle(out var declarator) &&
                    declarator.Initializer?.Value.IsKind(SyntaxKind.NullLiteralExpression) == true &&
                    body.Statements.TryFirst(out var statement) &&
                    statement is ExpressionStatementSyntax { Expression: AssignmentExpressionSyntax assignment })
                {
                    before = before.AddRange(Lines(endOfLine, statement.GetLeadingTrivia()));
                    body = body.WithStatements(body.Statements.RemoveAt(0));
                    var variables = SyntaxFactory.SingletonSeparatedList(declarator.WithInitializer(SyntaxFactory.EqualsValueClause(assignment.Right.WithoutTrailingTrivia())));
                    declaration = configured is null
                        ? SyntaxFactory.VariableDeclaration(SyntaxFactory.ParseTypeName("var"), variables)
                        : declaration.WithVariables(variables);
                    currentDeclaration = currentDeclaration.WithDeclaration(declaration.WithLeadingTrivia(currentDeclaration.GetLeadingTrivia()));
                    if (statement.GetTrailingTrivia().Any(IsKept))
                    {
                        currentDeclaration = currentDeclaration.WithTrailingTrivia(Lines(endOfLine, currentDeclaration.GetTrailingTrivia()).AddRange(statement.GetTrailingTrivia()));
                    }
                }

                body = body.WithOpenBraceToken(body.OpenBraceToken.WithLeadingTrivia(SyntaxFactory.ElasticMarker));
                if (before.Any(SyntaxKind.IfDirectiveTrivia))
                {
                    var firstToken = body.OpenBraceToken.GetNextToken();
                    body = body.ReplaceToken(firstToken, firstToken.WithLeadingTrivia(before.AddRange(firstToken.LeadingTrivia)));
                    before = SyntaxTriviaList.Empty;
                }

                // The comments and directives of the finally clause stay at the end of the body.
                var finallyTokens = currentTry.Finally?.DescendantTokens().ToArray() ?? [];
                var after = Lines(
                    endOfLine,
                    [
                        body.CloseBraceToken.LeadingTrivia,
                        body.CloseBraceToken.TrailingTrivia,
                        .. finallyTokens.SelectMany(x => new[] { x.LeadingTrivia, x == currentTry.GetLastToken() ? default : x.TrailingTrivia }),
                    ]);
                body = body.WithCloseBraceToken(
                    body.CloseBraceToken
                        .WithLeadingTrivia(after.Any() ? after : body.CloseBraceToken.LeadingTrivia)
                        .WithTrailingTrivia(currentTry.GetTrailingTrivia()));
                return (CreateUsing(currentDeclaration, awaitKeyword, configured, body, before, endOfLine), SyntaxTriviaList.Empty);
            });
    }

    private static void ReplaceSiblingsWithUsing(
        DocumentEditor editor,
        LocalDeclarationStatementSyntax localDeclarationStatement,
        ExpressionStatementSyntax expressionStatement,
        IReadOnlyList<(LocalDeclarationStatementSyntax Statement, TypeSyntax Type)> hoisted,
        SyntaxToken awaitKeyword,
        ExpressionSyntax? configured)
    {
        foreach (var (statement, _) in hoisted)
        {
            editor.TrackNode(statement);
        }

        var endOfLine = EndOfLine(localDeclarationStatement);
        ReplaceStatements(
            editor,
            localDeclarationStatement,
            expressionStatement,
            (statements, first, last) =>
            {
                // The fix of another local can have moved the declaration out of its using statement, the value is then assigned later.
                if (statements[first] is not LocalDeclarationStatementSyntax { Declaration.Variables: var variables, Parent: { } container } currentDeclaration ||
                    variables.Any(x => x.Initializer is null))
                {
                    return null;
                }

                var currentHoisted = hoisted.Select(x => (Statement: container.GetCurrentNode(x.Statement), x.Type)).ToArray();
                var result = new List<StatementSyntax>();
                var moved = new List<StatementSyntax>();
                var pending = SyntaxTriviaList.Empty;
                foreach (var statement in statements.Skip(first + 1).Take(last - first - 1))
                {
                    if (statement is LocalDeclarationStatementSyntax hoistedStatement &&
                        currentHoisted.TryFirst(x => x.Statement == statement, out var match))
                    {
                        // The comments and directives stay in the using statement with the assignment.
                        var hoistedLeading = SyntaxTriviaList.Empty;
                        if (hoistedStatement.Declaration.Variables.Any(x => x.Initializer is { }))
                        {
                            moved.AddRange(Assignments(WithPending(hoistedStatement)));
                        }
                        else if (Lines(endOfLine, hoistedStatement.GetLeadingTrivia(), hoistedStatement.GetTrailingTrivia()) is var lines &&
                                 lines.Any(x => x.IsDirective))
                        {
                            pending = pending.AddRange(lines);
                        }
                        else
                        {
                            hoistedLeading = lines;
                        }

                        // The annotations are kept for the fix of another local that moves the declaration further out.
                        result.Add(
                            hoistedStatement.CopyAnnotationsTo(
                                Prepend(
                                    SyntaxFactory.LocalDeclarationStatement(
                                                     SyntaxFactory.VariableDeclaration(
                                                         match.Type,
                                                         SyntaxFactory.SeparatedList(hoistedStatement.Declaration.Variables.Select(v => SyntaxFactory.VariableDeclarator(v.Identifier.WithoutTrivia())))))
                                                 .WithAdditionalAnnotations(Formatter.Annotation),
                                    hoistedLeading)));
                    }
                    else
                    {
                        moved.Add(WithPending(statement));
                    }
                }

                // A directive before the declaration can end code that is not always compiled, the hoisted declarations go after it.
                var leading = currentDeclaration.GetLeadingTrivia();
                var count = leading.Count;
                while (count > 0 &&
                       !leading[count - 1].IsDirective)
                {
                    count--;
                }

                if (result.Count > 0 &&
                    count > 0)
                {
                    result[0] = Prepend(result[0], leading.Take(count));
                    currentDeclaration = currentDeclaration.WithLeadingTrivia(leading.Skip(count));
                }

                var dispose = statements[last];
                SplitDisposeTrivia(moved, pending.AddRange(dispose.GetLeadingTrivia()), out var inside, out var following);
                var block = SyntaxFactory.Block(moved);
                inside = Lines(endOfLine, inside).AddRange(InnerLines(dispose, endOfLine));
                if (inside.Any())
                {
                    block = block.WithCloseBraceToken(block.CloseBraceToken.WithLeadingTrivia(inside));
                    if (moved.Count == 0)
                    {
                        block = block.WithOpenBraceToken(block.OpenBraceToken.WithTrailingTrivia(endOfLine));
                    }
                }

                following = Lines(endOfLine, following);
                if (following.Where(IsKept).Take(1).Any(x => x.IsKind(SyntaxKind.RegionDirectiveTrivia)))
                {
                    following = following.Insert(0, endOfLine);
                }

                if (dispose.GetTrailingTrivia().Any(IsKept))
                {
                    block = block.WithTrailingTrivia(dispose.GetTrailingTrivia());
                }
                else if (following.Any())
                {
                    block = block.WithTrailingTrivia(endOfLine);
                }

                result.AddRange(CreateUsing(currentDeclaration, awaitKeyword, configured, block, SyntaxTriviaList.Empty, endOfLine));
                return (result, following);

                T WithPending<T>(T statement)
                    where T : StatementSyntax
                {
                    statement = Prepend(statement, pending);
                    pending = SyntaxTriviaList.Empty;
                    return statement;
                }
            });

        static IReadOnlyList<StatementSyntax> Assignments(LocalDeclarationStatementSyntax statement)
        {
            var assignments = new List<StatementSyntax>();
            foreach (var variable in statement.Declaration.Variables)
            {
                if (variable.Initializer is { Value: { } value })
                {
                    assignments.Add(
                        SyntaxFactory.ExpressionStatement(
                            SyntaxFactory.AssignmentExpression(
                                SyntaxKind.SimpleAssignmentExpression,
                                SyntaxFactory.IdentifierName(variable.Identifier.WithoutTrivia()),
                                value.WithoutTrivia())));
                }
            }

            if (statement.GetLeadingTrivia().Any(IsKept))
            {
                assignments[0] = assignments[0].WithLeadingTrivia(statement.GetLeadingTrivia());
            }

            if (statement.GetTrailingTrivia().Any(IsKept))
            {
                assignments[assignments.Count - 1] = assignments[assignments.Count - 1].WithTrailingTrivia(statement.GetTrailingTrivia());
            }

            return assignments;
        }
    }

    // The trivia before the dispose call stays at the end of the using block, except a #region that contains the call
    // and an #endregion of a region that contains the declaration: they go after the block, so that regions and blocks nest.
    private static void SplitDisposeTrivia(IReadOnlyList<StatementSyntax> moved, SyntaxTriviaList trivia, out SyntaxTriviaList inside, out SyntaxTriviaList following)
    {
        inside = trivia;
        following = SyntaxTriviaList.Empty;

        // Disabled code can use the local, it must stay in the block.
        if (trivia.Any(SyntaxKind.IfDirectiveTrivia))
        {
            return;
        }

        var depth = 0;
        foreach (var descendant in moved.SelectMany(x => x.DescendantTrivia()))
        {
            depth = Math.Max(0, depth + RegionChange(descendant));
        }

        var count = depth == 0 ? 0 : -1;
        for (var i = 0; i < trivia.Count; i++)
        {
            depth += RegionChange(trivia[i]);
            if (depth < 0)
            {
                break;
            }

            if (depth == 0)
            {
                count = i + 1;
            }
        }

        if (count < 0 ||
            count == trivia.Count)
        {
            return;
        }

        while (count > 0 &&
               trivia[count - 1].IsKind(SyntaxKind.WhitespaceTrivia))
        {
            count--;
        }

        inside = SyntaxFactory.TriviaList(trivia.Take(count));
        following = SyntaxFactory.TriviaList(trivia.Skip(count));

        static int RegionChange(SyntaxTrivia trivia) => trivia.Kind() switch
        {
            SyntaxKind.RegionDirectiveTrivia => 1,
            SyntaxKind.EndRegionDirectiveTrivia => -1,
            _ => 0,
        };
    }

    private static bool HasBalancedConditions(StatementSyntax first, StatementSyntax last)
    {
        if (first.Parent is not { } parent)
        {
            return true;
        }

        var depth = 0;
        foreach (var trivia in parent.DescendantTrivia(Microsoft.CodeAnalysis.Text.TextSpan.FromBounds(first.SpanStart, last.Span.End)))
        {
            if (trivia.SpanStart < first.SpanStart ||
                trivia.SpanStart >= last.Span.End)
            {
                continue;
            }

            switch (trivia.Kind())
            {
                case SyntaxKind.IfDirectiveTrivia:
                    depth++;
                    break;
                case SyntaxKind.EndIfDirectiveTrivia:
                    depth--;
                    break;
                case SyntaxKind.ElseDirectiveTrivia or SyntaxKind.ElifDirectiveTrivia when depth == 0:
                    return false;
            }

            if (depth < 0)
            {
                return false;
            }
        }

        return depth == 0;
    }

    // Comments, directives and disabled code are kept, white space is left to the formatter.
    private static bool IsKept(SyntaxTrivia trivia) => !trivia.IsKind(SyntaxKind.WhitespaceTrivia) && !trivia.IsKind(SyntaxKind.EndOfLineTrivia);

    // The parts that have comments or directives, each ending with a single end of line.
    private static SyntaxTriviaList Lines(SyntaxTrivia endOfLine, params SyntaxTriviaList[] parts)
    {
        var lines = SyntaxTriviaList.Empty;
        foreach (var part in parts)
        {
            if (!part.Any(IsKept))
            {
                continue;
            }

            var count = part.Count;
            while (!IsKept(part[count - 1]))
            {
                count--;
            }

            lines = lines.AddRange(part.Take(count));
            if (!part[count - 1].ToFullString().EndsWith("\n", StringComparison.Ordinal))
            {
                lines = lines.Add(endOfLine);
            }
        }

        return lines;
    }

    private static T Prepend<T>(T node, IEnumerable<SyntaxTrivia> trivia)
        where T : SyntaxNode
    {
        var prepended = SyntaxFactory.TriviaList(trivia);
        return prepended.Any()
            ? node.WithLeadingTrivia(prepended.AddRange(node.GetLeadingTrivia()))
            : node;
    }

    // The comments between the tokens of the statement.
    private static SyntaxTriviaList InnerLines(StatementSyntax statement, SyntaxTrivia endOfLine)
    {
        var first = statement.GetFirstToken();
        var last = statement.GetLastToken();
        return Lines(
            endOfLine,
            statement.DescendantTokens()
                     .SelectMany(x => new[] { x == first ? default : x.LeadingTrivia, x == last ? default : x.TrailingTrivia })
                     .ToArray());
    }

    private static SyntaxTrivia EndOfLine(SyntaxNode node)
    {
        foreach (var trivia in node.SyntaxTree.GetRoot().DescendantTrivia())
        {
            if (trivia.IsKind(SyntaxKind.EndOfLineTrivia))
            {
                return trivia;
            }
        }

        return SyntaxFactory.ElasticCarriageReturnLineFeed;
    }

    // With Fix All, several fixes share the editor and a statement moved by one fix can be the subject of another.
    // Each fix therefore replaces the enclosing scope and works on the current version of its statements.
    // When another fix separated the first statement from the last, as for two locals disposed in the order of their declarations, this one changes nothing.
    private static void ReplaceStatements(DocumentEditor editor, StatementSyntax firstStatement, StatementSyntax lastStatement, Func<SyntaxList<StatementSyntax>, int, int, (IReadOnlyList<StatementSyntax> Statements, SyntaxTriviaList Following)?> replace)
    {
        if (firstStatement.Parent is not { } scope)
        {
            return;
        }

        editor.TrackNode(firstStatement);
        editor.TrackNode(lastStatement);
        editor.ReplaceNode(
            scope,
            (current, _) =>
            {
                if (current.GetCurrentNode(firstStatement) is not { Parent: { } container } currentFirst ||
                    current.GetCurrentNode(lastStatement) is not { } currentLast ||
                    currentLast.Parent != container ||
                    !TrySiblingStatements(container, out var statements))
                {
                    return current;
                }

                var first = statements.IndexOf(currentFirst);
                var last = statements.IndexOf(currentLast);
                if (replace(statements, first, last) is not { } replacement)
                {
                    return current;
                }

                var newStatements = SyntaxFactory.List(statements.Take(first).Concat(replacement.Statements).Concat(statements.Skip(last + 1)));
                SyntaxNode newContainer = container switch
                {
                    BlockSyntax block => block.WithStatements(newStatements),
                    SwitchSectionSyntax switchSection => switchSection.WithStatements(newStatements),
                    _ => container,
                };

                if (replacement.Following.Any() &&
                    TrySiblingStatements(newContainer, out newStatements))
                {
                    var next = newStatements[first + replacement.Statements.Count - 1].GetLastToken().GetNextToken();
                    newContainer = newContainer.ReplaceToken(next, next.WithLeadingTrivia(replacement.Following.AddRange(next.LeadingTrivia)));
                }

                return container == current
                    ? newContainer
                    : current.ReplaceNode(container, newContainer);
            });
    }

    // The configured local stays declared before the using statement, otherwise the using statement declares the local.
    // It then keeps the annotations of the declaration, because the editor throws when another fix tracks a node that is gone.
    private static IReadOnlyList<StatementSyntax> CreateUsing(LocalDeclarationStatementSyntax statement, SyntaxToken awaitKeyword, ExpressionSyntax? configured, BlockSyntax block, SyntaxTriviaList before, SyntaxTrivia endOfLine)
    {
        block = block.WithAdditionalAnnotations(Formatter.Annotation);
        if (configured is not null)
        {
            return [statement, Prepend(UsingStatement(awaitKeyword, null, configured, block), before)];
        }

        var usingStatement = UsingStatement(awaitKeyword, statement.Declaration.WithoutTrivia(), null, block);
        var trailing = Lines(endOfLine, statement.Declaration.GetTrailingTrivia(), statement.SemicolonToken.LeadingTrivia, statement.SemicolonToken.TrailingTrivia);
        if (trailing.Any())
        {
            usingStatement = usingStatement.WithCloseParenToken(usingStatement.CloseParenToken.WithTrailingTrivia(trailing));
        }

        var leading = statement.GetLeadingTrivia();
        if (before.Any())
        {
            var indentation = leading.Reverse().TakeWhile(x => x.IsKind(SyntaxKind.WhitespaceTrivia)).ToArray();
            leading = SyntaxFactory.TriviaList(leading.Take(leading.Count - indentation.Length).Concat(before).Concat(indentation));
        }

        return [statement.CopyAnnotationsTo(usingStatement.WithLeadingTrivia(leading))];
    }

    private static UsingStatementSyntax UsingStatement(SyntaxToken awaitKeyword, VariableDeclarationSyntax? declaration, ExpressionSyntax? expression, BlockSyntax block)
    {
        return SyntaxFactory.UsingStatement(declaration, expression, block)
                            .WithAwaitKeyword(awaitKeyword);
    }

    // local.ConfigureAwait(...), with the arguments of the call on the result of local.DisposeAsync().
    private static InvocationExpressionSyntax ConfiguredUsingExpression(InvocationExpressionSyntax disposeAsync, InvocationExpressionSyntax configureAwait)
    {
        var local = disposeAsync.Expression is MemberAccessExpressionSyntax { Expression: { } expression }
            ? expression.WithoutTrivia()
            : disposeAsync.Expression.WithoutTrivia();
        return SyntaxFactory.InvocationExpression(
            SyntaxFactory.MemberAccessExpression(
                SyntaxKind.SimpleMemberAccessExpression,
                local,
                SyntaxFactory.IdentifierName("ConfigureAwait")),
            configureAwait.ArgumentList.WithoutTrivia());
    }

    // The ConfigureAwait extension method of IAsyncDisposable needs System.Threading.Tasks in scope.
    private static bool BindsConfigureAwait(InvocationExpressionSyntax configured, InvocationExpressionSyntax location, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        return semanticModel.GetSpeculativeSymbolInfo(location.SpanStart, configured, SpeculativeBindingOption.BindAsExpression).Symbol is IMethodSymbol;
    }
}
