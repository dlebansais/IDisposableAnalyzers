namespace IDisposableAnalyzers;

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

[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(CreateAndAssignFieldFix))]
[Shared]
internal class CreateAndAssignFieldFix : DocumentEditorCodeFixProvider
{
    public override ImmutableArray<string> FixableDiagnosticIds { get; } = ImmutableArray.Create(
        Descriptors.IDISP001DisposeCreated.Id,
        Descriptors.IDISP004DoNotIgnoreCreated.Id);

    protected override DocumentEditorFixAllProvider? FixAllProvider() => null;

    protected override async Task RegisterCodeFixesAsync(DocumentEditorCodeFixContext context)
    {
        var syntaxRoot = await context.Document.GetSyntaxRootAsync(context.CancellationToken)
                                      .ConfigureAwait(false);
        var semanticModel = await context.Document.GetSemanticModelAsync(context.CancellationToken)
                                         .ConfigureAwait(false);

        foreach (var diagnostic in context.Diagnostics)
        {
            if (diagnostic.Id == Descriptors.IDISP001DisposeCreated.Id &&
                syntaxRoot?.FindNode(diagnostic.Location.SourceSpan).FirstAncestorOrSelf<LocalDeclarationStatementSyntax>() is { } localDeclaration &&
                localDeclaration is { Declaration: { Type: { } type, Variables: { Count: 1 } variables }, Parent: BlockSyntax { Parent: ConstructorDeclarationSyntax localCtor } } &&
                variables[0] is { Initializer: { } } local &&
                localDeclaration.TryFirstAncestor(out TypeDeclarationSyntax? containingType))
            {
                context.RegisterCodeFix(
                    "Create and assign field.",
                    (editor, cancellationToken) => CreateAndAssignFieldAsync(editor, cancellationToken),
                    "Create and assign field.",
                    diagnostic);

                async Task CreateAndAssignFieldAsync(DocumentEditor editor, CancellationToken cancellationToken)
                {
                    var fieldAccess = await editor.AddFieldAsync(
                                                      containingType!,
                                                      local!.Identifier.ValueText,
                                                      Accessibility.Private,
                                                      FieldModifiers(localCtor!),
                                                      editor.SemanticModel.GetType(type!, cancellationToken)!,
                                                      cancellationToken)
                                                  .ConfigureAwait(false);

                    if (editor.SemanticModel.GetDeclaredSymbol(local, cancellationToken) is { } localSymbol)
                    {
                        foreach (var identifier in localCtor.DescendantNodes().OfType<IdentifierNameSyntax>())
                        {
                            if (identifier.Identifier.ValueText == local.Identifier.ValueText &&
                                SymbolEqualityComparer.Default.Equals(editor.SemanticModel.GetSymbolInfo(identifier, cancellationToken).Symbol, localSymbol))
                            {
                                editor.ReplaceNode(
                                    identifier,
                                    (x, _) => fieldAccess.WithTriviaFrom(x));
                            }
                        }
                    }

                    editor.ReplaceNode(
                        localDeclaration,
                        (x, g) => g.ExpressionStatement(
                                       g.AssignmentStatement(fieldAccess, local.Initializer!.Value))
                                   .WithTriviaFrom(x));
                }
            }
            else if (diagnostic.Id == Descriptors.IDISP004DoNotIgnoreCreated.Id &&
                     syntaxRoot?.FindNode(diagnostic.Location.SourceSpan).FirstAncestorOrSelf<ExpressionStatementSyntax>() is { } statement &&
                     IgnoredCreation.IsDisposableStatement(statement, semanticModel, context.CancellationToken) &&
                     statement.Ancestors().FirstOrDefault(x => x is ConstructorDeclarationSyntax or AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax) is ConstructorDeclarationSyntax { Parent: TypeDeclarationSyntax parent } ctor)
            {
                context.RegisterCodeFix(
                    "Create and assign field.",
                    (editor, cancellationToken) => CreateAndAssignFieldAsync(editor, cancellationToken),
                    "Create and assign field.",
                    diagnostic);

                async Task CreateAndAssignFieldAsync(DocumentEditor editor, CancellationToken cancellationToken)
                {
                    var fieldAccess = await editor.AddFieldAsync(
                                                      parent,
                                                      "disposable",
                                                      Accessibility.Private,
                                                      FieldModifiers(ctor),
                                                      IDisposableFactory.SystemIDisposable,
                                                      cancellationToken)
                                                  .ConfigureAwait(false);

                    _ = editor.ReplaceNode(
                        statement!,
                        x => SyntaxFactory.ExpressionStatement(
                                       SyntaxFactory.AssignmentExpression(SyntaxKind.SimpleAssignmentExpression, fieldAccess, x.Expression))
                                   .WithTriviaFrom(x));
                }
            }
        }
    }

    private static DeclarationModifiers FieldModifiers(ConstructorDeclarationSyntax ctor)
    {
        return DeclarationModifiers.ReadOnly.WithIsStatic(ctor.Modifiers.Any(SyntaxKind.StaticKeyword));
    }
}
