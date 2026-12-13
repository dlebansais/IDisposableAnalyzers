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

[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(DisposeMemberFix))]
[Shared]
internal class DisposeMemberFix : DocumentEditorCodeFixProvider
{
    public override ImmutableArray<string> FixableDiagnosticIds { get; } = ImmutableArray.Create(Descriptors.IDISP002DisposeMember.Id);

    protected override async Task RegisterCodeFixesAsync(DocumentEditorCodeFixContext context)
    {
        var syntaxRoot = await context.Document.GetSyntaxRootAsync(context.CancellationToken)
                                      .ConfigureAwait(false);

        var semanticModel = await context.Document.GetSemanticModelAsync(context.CancellationToken)
                                         .ConfigureAwait(false);

        foreach (var diagnostic in context.Diagnostics)
        {
            if (syntaxRoot?.FindNode(diagnostic.Location.SourceSpan) is MemberDeclarationSyntax member &&
                semanticModel is { } &&
                semanticModel.TryGetSymbol(member, context.CancellationToken, out ISymbol? symbol) &&
                FieldOrProperty.TryCreate(symbol, out var disposable))
            {
                // A cleanup in another part of a partial type can be in another document, which this fix does not edit.
                if (diagnostic.AdditionalLocations.TrySingle(out var additionalLocation) &&
                    additionalLocation.SourceTree == syntaxRoot.SyntaxTree &&
                    syntaxRoot.TryFindNodeOrAncestor(additionalLocation, out MethodDeclarationSyntax? method))
                {
                    // A tuple member is disposed element by element, with a statement for each created element that is not disposed yet.
                    StatementSyntax[]? elementStatements = null;
                    if (Disposable.IsTupleMember(disposable.Type))
                    {
                        elementStatements = TupleElementDisposeStatements(disposable, method, semanticModel, context.CancellationToken);
                        if (elementStatements is null ||
                            method is { Identifier.ValueText: "DisposeAsync" or "DisposeAsyncCore" })
                        {
                            continue;
                        }
                    }

                    // A member that implements only IAsyncDisposable cannot be disposed in a synchronous method.
                    // In a test cleanup method, it is disposed by awaiting DisposeAsync, and the method becomes async if needed.
                    if (elementStatements is null &&
                        method is not { Identifier.ValueText: "DisposeAsync" or "DisposeAsyncCore" } &&
                        Disposable.IsAsyncOnly(disposable, semanticModel, context.CancellationToken))
                    {
                        if (method is not { Identifier.ValueText: "Dispose" } &&
                            await AsyncCleanup.CanAwaitInAsync(method, context.Document, semanticModel, context.CancellationToken).ConfigureAwait(false))
                        {
                            context.RegisterCodeFix(
                                $"{symbol.Name}.DisposeAsync() in {method}",
                                (editor, cancellationToken) => AsyncCleanup.AddAwaitedStatement(
                                    editor,
                                    method,
                                    IDisposableFactory.DisposeAsyncStatementCheckingNull(disposable, method, editor.SemanticModel, cancellationToken)),
                                "TearDown",
                                diagnostic);
                        }

                        continue;
                    }

                    switch (method)
                    {
                        // A statement added after a final throw, such as in a generated stub, is unreachable.
                        case { Body: { } }
                            when AddsAfterFinalThrow(method, semanticModel, context.CancellationToken):
                            break;
                        case { Identifier.ValueText: "DisposeAsync" or "DisposeAsyncCore" }
                            when IDisposableFactory.MemberAccessContext.Create(disposable, method, semanticModel, context.CancellationToken) is { NotNull: { } } &&
                                 CanBecomeAsync(method):
                            context.RegisterCodeFix(
                                $"{symbol.Name}.DisposeAsync() in {method}",
                                (editor, cancellationToken) => editor.ReplaceNode(
                                    method,
                                    x => DisposeAsync(x, editor, cancellationToken)),
                                "DisposeAsync",
                                diagnostic);

                            MethodDeclarationSyntax DisposeAsync(MethodDeclarationSyntax old, DocumentEditor editor, CancellationToken cancellationToken)
                            {
                                // A member that implements only IDisposable is disposed synchronously: a cast to IAsyncDisposable would throw.
                                if (IsSyncOnly(disposable, editor.SemanticModel.Compilation))
                                {
                                    return WithSyncDisposeStatement(old, IDisposableFactory.DisposeStatement(disposable, method!, editor.SemanticModel, cancellationToken));
                                }

                                return old switch
                                {
                                    { ExpressionBody.Expression: { } expression }
                                        when IsCompleted(expression)
                                    => old.AsBlockBody(
                                        IDisposableFactory.DisposeAsyncStatement(disposable, method!, editor.SemanticModel, cancellationToken))
                                          .WithAsync(),
                                    { ExpressionBody.Expression: { } expression }
                                        when old.Modifiers.Any(SyntaxKind.AsyncKeyword)
                                    => old.AsBlockBody(
                                        SyntaxFactory.ExpressionStatement(expression),
                                        IDisposableFactory.DisposeAsyncStatement(disposable, method!, editor.SemanticModel, cancellationToken))
                                          .WithAsync(),
                                    { ExpressionBody.Expression: { } expression }
                                    => old.AsBlockBody(
                                        AwaitStatement(expression),
                                        IDisposableFactory.DisposeAsyncStatement(disposable, method!, editor.SemanticModel, cancellationToken))
                                          .WithAsync(),
                                    { Body: { } body }
                                    => old.WithBody(
                                        WithAwaitedFinalReturn(body).AddStatements(IDisposableFactory.DisposeAsyncStatement(disposable, method!, editor.SemanticModel, cancellationToken)))
                                          .WithAsync(),
                                    _ => throw new InvalidOperationException("Error generating DisposeAsync"),
                                };
                            }

                            break;
                        case { Identifier.ValueText: "Dispose", ParameterList.Parameters: { Count: 1 } parameters, Body: { } body }:
                            context.RegisterCodeFix(
                                $"{symbol.Name}.Dispose() in {method}",
                                (editor, token) => DisposeInVirtual(editor, token),
                                "Dispose member",
                                diagnostic);

                            void DisposeInVirtual(DocumentEditor editor, CancellationToken cancellationToken)
                            {
                                if (TryFindIfNotDisposingReturn(method!, out var ifNotDisposingReturn) &&
                                    ifNotDisposingReturn.Parent is BlockSyntax)
                                {
                                    editor.InsertAfter(
                                        ifNotDisposingReturn,
                                        DisposeStatements(editor.SemanticModel, cancellationToken));
                                }
                                else if (TryFindIfDisposing(method!, out var ifDisposing))
                                {
                                    _ = editor.ReplaceNode(
                                        ifDisposing.Statement,
                                        x => x is BlockSyntax ifBlock
                                            ? ifBlock.AddStatements(DisposeStatements(editor.SemanticModel, cancellationToken))
                                            : SyntaxFactory.Block(new[] { x }.Concat(DisposeStatements(editor.SemanticModel, cancellationToken))));
                                }
                                else
                                {
                                    ifDisposing = SyntaxFactory.IfStatement(
                                        SyntaxFactory.IdentifierName(parameters[0].Identifier),
                                        SyntaxFactory.Block(DisposeStatements(editor.SemanticModel, cancellationToken)));
                                    if (DisposeMethod.FindBaseCall(method!, editor.SemanticModel, cancellationToken) is { Parent: { } } baseCall)
                                    {
                                        editor.InsertBefore(baseCall.Parent, ifDisposing);
                                    }
                                    else
                                    {
                                        _ = editor.ReplaceNode(body!, x => x.AddStatements(ifDisposing));
                                    }
                                }
                            }

                            break;
                        case { Identifier.ValueText: "Dispose", ParameterList.Parameters.Count: 0, Body: { } body }:
                            context.RegisterCodeFix(
                                $"{symbol.Name}.Dispose() in {method}",
                                (editor, cancellationToken) => DisposeWhenNoParameter(editor, cancellationToken),
                                "Dispose member",
                                diagnostic);

                            void DisposeWhenNoParameter(DocumentEditor editor, CancellationToken cancellationToken)
                            {
                                if (DisposeMethod.FindBaseCall(method!, editor.SemanticModel, cancellationToken) is { Parent: { } } baseCall)
                                {
                                    editor.InsertBefore(
                                        baseCall.Parent,
                                        DisposeStatements(editor.SemanticModel, cancellationToken));
                                }
                                else
                                {
                                    _ = editor.ReplaceNode(
                                        body!,
                                        x => x.AddStatements(DisposeStatements(editor.SemanticModel, cancellationToken)));
                                }
                            }

                            break;

                        // A throw expression body, such as a generated stub, cannot become a statement.
                        case { ExpressionBody.Expression: ThrowExpressionSyntax }:
                            break;
                        case { Identifier.ValueText: "Dispose", ParameterList.Parameters.Count: 0, ExpressionBody.Expression: { } expression }:
                            context.RegisterCodeFix(
                                $"{symbol.Name}.Dispose() in {method}",
                                (editor, cancellationToken) => editor.ReplaceNode(
                                    method,
                                    x => x.AsBlockBody(
                                        [SyntaxFactory.ExpressionStatement(expression), .. DisposeStatements(editor.SemanticModel, cancellationToken)])),
                                "Dispose member",
                                diagnostic);
                            break;
                        case { Identifier.ValueText: "Dispose" }:
                        case { Identifier.ValueText: "DisposeAsync" or "DisposeAsyncCore" }:
                            break;

                        // An abstract or incomplete cleanup method has no statements to add to.
                        case { Body: null, ExpressionBody: null }:
                            break;
                        default:
                            context.RegisterCodeFix(
                                $"{symbol.Name}.Dispose() in {method}",
                                (editor, cancellationToken) => editor.ReplaceNode(
                                    method,
                                    x => Dispose(x, editor, cancellationToken)),
                                "TearDown",
                                diagnostic);

                            MethodDeclarationSyntax Dispose(MethodDeclarationSyntax old, DocumentEditor editor, CancellationToken cancellationToken)
                            {
                                return old switch
                                {
                                    { ExpressionBody.Expression: { } expression }
                                    => old.AsBlockBody(
                                        [SyntaxFactory.ExpressionStatement(expression), .. DisposeStatements(editor.SemanticModel, cancellationToken)]),
                                    { Body: { } body }
                                    => old.WithBody(body.AddStatements(
                                                        DisposeStatements(editor.SemanticModel, cancellationToken))),
                                    _ => throw new InvalidOperationException("Error generating Dispose"),
                                };
                            }

                            break;
                    }

                    StatementSyntax[] DisposeStatements(SemanticModel editorSemanticModel, CancellationToken cancellationToken)
                    {
                        return elementStatements ?? [IDisposableFactory.DisposeStatement(disposable, method!, editorSemanticModel, cancellationToken)];
                    }
                }
            }
        }
    }

    // A dispose statement for each created element of a tuple member that is not disposed in the method, or null when there is none or when one of them can only be disposed asynchronously.
    private static StatementSyntax[]? TupleElementDisposeStatements(FieldOrProperty member, MethodDeclarationSyntax method, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        if (member.Type is not INamedTypeSymbol tupleType)
        {
            return null;
        }

        var created = Disposable.CreatedTupleElements(member, semanticModel, cancellationToken, out _);
        using var walker = DisposeWalker.Borrow(method, semanticModel, cancellationToken);
        var undisposed = Disposable.UndisposedTupleElements(member, created, walker, semanticModel, cancellationToken);
        if (undisposed.Count == 0)
        {
            return null;
        }

        var tuple = IDisposableFactory.MemberAccess(member, semanticModel, cancellationToken).WithoutTrivia();
        var statements = new StatementSyntax[undisposed.Count];
        for (var i = 0; i < undisposed.Count; i++)
        {
            var position = undisposed[i];
            if (Disposable.IsTupleElementAsyncOnly(tupleType, position, semanticModel.Compilation))
            {
                return null;
            }

            var element = SyntaxFactory.MemberAccessExpression(
                SyntaxKind.SimpleMemberAccessExpression,
                tuple,
                SyntaxFactory.IdentifierName(Disposable.TupleElementName(tupleType, position)));
            var type = Disposable.TupleElementType(tupleType, position);
            if (type.IsAssignableTo(KnownSymbols.IDisposable, semanticModel.Compilation) &&
                DisposeMethod.Find(type, semanticModel.Compilation, Search.Recursive) is { ExplicitInterfaceImplementations.IsEmpty: true })
            {
                statements[i] = (type.NullableAnnotation != NullableAnnotation.NotAnnotated
                    ? IDisposableFactory.ConditionalDisposeStatement(element)
                    : IDisposableFactory.DisposeStatement(element)).WithLeadingElasticLineFeed();
            }
            else
            {
                statements[i] = IDisposableFactory.ConditionalDisposeStatement(IDisposableFactory.AsIDisposable(element)).WithLeadingElasticLineFeed();
            }
        }

        return statements;
    }

    // A method that is not async can become async only when it returns a task once, as its last statement.
    // A throw expression body, such as a generated stub, has no task to await and cannot become a statement.
    private static bool CanBecomeAsync(MethodDeclarationSyntax method)
    {
        if (method.ExpressionBody?.Expression is ThrowExpressionSyntax)
        {
            return false;
        }

        if (method.Modifiers.Any(SyntaxKind.AsyncKeyword))
        {
            return true;
        }

        return method switch
        {
            { ExpressionBody: { } } => true,
            { Body: { } body } => ReturnStatements(body).ToArray() switch
            {
                { Length: 0 } => true,
                { Length: 1 } returns => returns[0] == body.Statements.LastOrDefault() && returns[0].Expression is not null,
                _ => false,
            },
            _ => false,
        };
    }

    // The dispose statements go after the last statement, except in a Dispose method that checks disposing or calls the base Dispose.
    private static bool AddsAfterFinalThrow(MethodDeclarationSyntax method, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        if (method.Body?.Statements.LastOrDefault() is not ThrowStatementSyntax)
        {
            return false;
        }

        return method switch
        {
            { Identifier.ValueText: "Dispose", ParameterList.Parameters.Count: 1 }
            => !(TryFindIfNotDisposingReturn(method, out var ifNotDisposingReturn) && ifNotDisposingReturn.Parent is BlockSyntax) &&
               !TryFindIfDisposing(method, out _) &&
               DisposeMethod.FindBaseCall(method, semanticModel, cancellationToken) is not { Parent: { } },
            { Identifier.ValueText: "Dispose", ParameterList.Parameters.Count: 0 }
            => DisposeMethod.FindBaseCall(method, semanticModel, cancellationToken) is not { Parent: { } },
            _ => true,
        };
    }

    private static bool IsSyncOnly(FieldOrProperty disposable, Compilation compilation)
    {
        return disposable.Type.IsAssignableTo(KnownSymbols.IDisposable, compilation) &&
               !disposable.Type.IsAssignableTo(KnownSymbols.IAsyncDisposable, compilation);
    }

    private static MethodDeclarationSyntax WithSyncDisposeStatement(MethodDeclarationSyntax method, StatementSyntax statement)
    {
        return method switch
        {
            { ExpressionBody.Expression: { } expression }
                when method.Modifiers.Any(SyntaxKind.AsyncKeyword)
            => method.AsBlockBody(SyntaxFactory.ExpressionStatement(expression), statement),
            { ExpressionBody.Expression: { } expression }
            => method.AsBlockBody(statement, SyntaxFactory.ReturnStatement(expression)),
            { Body: { } body }
                when body.Statements.LastOrDefault() is ReturnStatementSyntax finalReturn
            => method.WithBody(body.InsertNodesBefore(finalReturn, [statement])),
            { Body: { } body }
            => method.WithBody(body.AddStatements(statement)),
            _ => throw new InvalidOperationException("Error generating DisposeAsync"),
        };
    }

    // A final return of a completed task is removed; another task is awaited, as the method becomes async.
    private static BlockSyntax WithAwaitedFinalReturn(BlockSyntax body)
    {
        return body.Statements.LastOrDefault() switch
        {
            ReturnStatementSyntax { Expression: { } expression } finalReturn
                when IsCompleted(expression)
            => body.WithStatements(body.Statements.Remove(finalReturn)),
            ReturnStatementSyntax { Expression: { } expression } finalReturn
            => body.ReplaceNode(finalReturn, AwaitStatement(expression).WithTriviaFrom(finalReturn)),
            _ => body,
        };
    }

    private static ExpressionStatementSyntax AwaitStatement(ExpressionSyntax task)
    {
        ExpressionSyntax receiver = task.WithoutTrivia() is var bare && bare is InvocationExpressionSyntax or MemberAccessExpressionSyntax or IdentifierNameSyntax or ParenthesizedExpressionSyntax
            ? bare
            : SyntaxFactory.ParenthesizedExpression(bare);

        return SyntaxFactory.ExpressionStatement(
            SyntaxFactory.AwaitExpression(
                expression: SyntaxFactory.InvocationExpression(
                    expression: SyntaxFactory.MemberAccessExpression(
                        kind: SyntaxKind.SimpleMemberAccessExpression,
                        expression: receiver,
                        name: SyntaxFactory.IdentifierName("ConfigureAwait")),
                    argumentList: SyntaxFactory.ArgumentList(
                        SyntaxFactory.SingletonSeparatedList(
                            SyntaxFactory.Argument(SyntaxFactory.LiteralExpression(SyntaxKind.FalseLiteralExpression)))))));
    }

    private static IEnumerable<ReturnStatementSyntax> ReturnStatements(BlockSyntax body)
    {
        return body.DescendantNodes(x => x is not (AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax))
                   .OfType<ReturnStatementSyntax>();
    }

    private static bool IsCompleted(ExpressionSyntax expression)
    {
        return expression switch
        {
            LiteralExpressionSyntax literal => literal.IsKind(SyntaxKind.DefaultLiteralExpression),
            DefaultExpressionSyntax => true,
            MemberAccessExpressionSyntax { Name.Identifier.ValueText: "CompletedTask" } => true,
            BaseObjectCreationExpressionSyntax { ArgumentList: null or { Arguments.Count: 0 }, Initializer: null } => true,
            _ => false,
        };
    }

    private static bool TryFindIfDisposing(MethodDeclarationSyntax disposeMethod, [NotNullWhen(true)] out IfStatementSyntax? result)
    {
        if (disposeMethod is { ParameterList.Parameters: { Count: 1 } parameters, Body: { } body } &&
            parameters[0] is { Type: { } type, Identifier.ValueText: { } valueText } &&
            type == KnownSymbols.Boolean)
        {
            foreach (var statement in body.Statements)
            {
                if (statement is IfStatementSyntax { Condition: IdentifierNameSyntax condition } ifStatement &&
                    condition.Identifier.ValueText == valueText)
                {
                    result = ifStatement;
                    return true;
                }
            }
        }

        result = null;
        return false;
    }

    private static bool TryFindIfNotDisposingReturn(MethodDeclarationSyntax disposeMethod, [NotNullWhen(true)] out IfStatementSyntax? result)
    {
        if (disposeMethod is { ParameterList.Parameters: { Count: 1 } parameters, Body: { } body } &&
            parameters[0] is { Type: { } type, Identifier.ValueText: { } valueText } &&
            type == KnownSymbols.Boolean)
        {
            foreach (var statement in body.Statements)
            {
                if (statement is IfStatementSyntax { Condition: PrefixUnaryExpressionSyntax { Operand: IdentifierNameSyntax operand } condition } ifStatement &&
                    condition.IsKind(SyntaxKind.LogicalNotExpression) &&
                    operand.Identifier.ValueText == valueText &&
                    IsReturn(ifStatement.Statement))
                {
                    result = ifStatement;
                    return true;
                }
            }
        }

        result = null;
        return false;

        static bool IsReturn(StatementSyntax statement)
        {
            return statement switch
            {
                ReturnStatementSyntax _ => true,
                BlockSyntax { Statements: { } statements } => statements.LastOrDefault() is ReturnStatementSyntax,
                _ => false,
            };
        }
    }
}
