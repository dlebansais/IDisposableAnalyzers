namespace IDisposableAnalyzers;

using System.Collections.Immutable;
using System.Composition;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Gu.Roslyn.CodeFixExtensions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.FindSymbols;

[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(SealFix))]
[Shared]
internal class SealFix : DocumentEditorCodeFixProvider
{
    public override ImmutableArray<string> FixableDiagnosticIds { get; } = ImmutableArray.Create(
        Descriptors.IDISP025SealDisposable.Id, Descriptors.IDISP026SealAsyncDisposable.Id);

    protected override DocumentEditorFixAllProvider? FixAllProvider() => null;

    protected override async Task RegisterCodeFixesAsync(DocumentEditorCodeFixContext context)
    {
        var syntaxRoot = await context.Document.GetSyntaxRootAsync(context.CancellationToken)
                                      .ConfigureAwait(false);

        foreach (var diagnostic in context.Diagnostics)
        {
            if (await HasDerivedTypesAsync(context.Document, syntaxRoot?.FindNode(diagnostic.Location.SourceSpan), context.CancellationToken).ConfigureAwait(false))
            {
                // Sealing a type that other types derive from breaks the build.
                continue;
            }

            if (await HasMembersToRewriteInOtherPartsAsync(context.Document, syntaxRoot?.FindNode(diagnostic.Location.SourceSpan), context.CancellationToken).ConfigureAwait(false))
            {
                // The fix rewrites only the reported declaration, a virtual or protected member of another part would not compile or would warn.
                continue;
            }

            if (syntaxRoot?.FindNode(diagnostic.Location.SourceSpan) is ClassDeclarationSyntax classDeclaration)
            {
                context.RegisterCodeFix(
                    "Seal",
                    e => e.Seal(classDeclaration),
                    equivalenceKey: nameof(SealFix),
                    diagnostic);
            }
            else if (syntaxRoot?.FindNode(diagnostic.Location.SourceSpan) is RecordDeclarationSyntax recordDeclaration &&
                     !recordDeclaration.Modifiers.Any(SyntaxKind.SealedKeyword))
            {
                context.RegisterCodeFix(
                    "Seal",
                    e => e.ReplaceNode(recordDeclaration, x => Seal(x)),
                    equivalenceKey: nameof(SealFix),
                    diagnostic);
            }
        }
    }

    private static async Task<bool> HasDerivedTypesAsync(Document document, SyntaxNode? node, CancellationToken cancellationToken)
    {
        if (node is not TypeDeclarationSyntax typeDeclaration)
        {
            return false;
        }

        var semanticModel = await document.GetSemanticModelAsync(cancellationToken).ConfigureAwait(false);
        if (semanticModel?.GetDeclaredSymbol(typeDeclaration, cancellationToken) is not INamedTypeSymbol type)
        {
            return false;
        }

        var derived = await SymbolFinder.FindDerivedClassesAsync(type, document.Project.Solution, transitive: false, cancellationToken: cancellationToken).ConfigureAwait(false);
        return derived.Any();
    }

    private static async Task<bool> HasMembersToRewriteInOtherPartsAsync(Document document, SyntaxNode? node, CancellationToken cancellationToken)
    {
        if (node is not TypeDeclarationSyntax typeDeclaration ||
            !typeDeclaration.Modifiers.Any(SyntaxKind.PartialKeyword))
        {
            return false;
        }

        var semanticModel = await document.GetSemanticModelAsync(cancellationToken).ConfigureAwait(false);
        if (semanticModel?.GetDeclaredSymbol(typeDeclaration, cancellationToken) is not INamedTypeSymbol type)
        {
            return false;
        }

        return type.GetMembers().Any(x => NeedsRewrite(x) && IsInOtherPart(x));

        static bool NeedsRewrite(ISymbol member)
        {
            return member is not INamedTypeSymbol &&
                   !member.IsImplicitlyDeclared &&
                   !member.IsOverride &&
                   (member.IsVirtual ||
                    member.DeclaredAccessibility is Accessibility.Protected or Accessibility.ProtectedOrInternal or Accessibility.ProtectedAndInternal);
        }

        bool IsInOtherPart(ISymbol member)
        {
            return member.DeclaringSyntaxReferences.Any(x => x.SyntaxTree != typeDeclaration.SyntaxTree || !typeDeclaration.Span.Contains(x.Span));
        }
    }

    private static RecordDeclarationSyntax Seal(RecordDeclarationSyntax recordDeclaration)
    {
        // Same rewrite as SealRewriter does for classes: protected -> private and remove virtual, top level members only.
        var rewriter = new SealRewriter();
        var members = recordDeclaration.Members.Select(x => x is BaseTypeDeclarationSyntax ? x : (MemberDeclarationSyntax)rewriter.Visit(x));
        var modifiers = recordDeclaration.Modifiers.IndexOf(SyntaxKind.PartialKeyword) is var index && index >= 0
            ? recordDeclaration.Modifiers.Insert(index, SyntaxFactory.Token(SyntaxKind.SealedKeyword))
            : recordDeclaration.Modifiers.Add(SyntaxFactory.Token(SyntaxKind.SealedKeyword));
        return recordDeclaration.WithMembers(SyntaxFactory.List(members))
                                .WithModifiers(modifiers);
    }
}
