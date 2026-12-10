namespace IDisposableAnalyzers;

using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using Gu.Roslyn.CodeFixExtensions;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Editing;
using Microsoft.CodeAnalysis.FindSymbols;

// A member that implements only IAsyncDisposable is disposed in a test cleanup method by awaiting DisposeAsync.
internal static class AsyncCleanup
{
    private static readonly IdentifierNameSyntax TaskName = SyntaxFactory.IdentifierName("Task");

    // An async Task method can await. A void method becomes async Task only when nothing depends on its signature.
    internal static async Task<bool> CanAwaitInAsync(MethodDeclarationSyntax method, Document document, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        // A throw expression body, such as a generated stub, cannot become a statement, and a statement added after a final throw is unreachable.
        if (method.ExpressionBody?.Expression is ThrowExpressionSyntax ||
            method.Body?.Statements.LastOrDefault() is ThrowStatementSyntax ||
            semanticModel.GetDeclaredSymbol(method, cancellationToken) is not { } symbol)
        {
            return false;
        }

        if (!symbol.ReturnsVoid)
        {
            return method.Modifiers.Any(SyntaxKind.AsyncKeyword);
        }

        if (symbol.IsVirtual ||
            symbol.IsOverride ||
            symbol.IsAbstract ||
            symbol.IsPartialDefinition ||
            symbol.PartialImplementationPart is not null ||
            symbol.PartialDefinitionPart is not null ||
            !symbol.ExplicitInterfaceImplementations.IsEmpty ||
            ImplementsInterfaceMember(symbol))
        {
            return false;
        }

        var references = await SymbolFinder.FindReferencesAsync(symbol, document.Project.Solution, cancellationToken).ConfigureAwait(false);
        return references.All(x => !x.Locations.Any());
    }

    // Adds the statement at the end of the method, and makes a void method async Task.
    internal static void AddAwaitedStatement(DocumentEditor editor, MethodDeclarationSyntax method, StatementSyntax statement)
    {
        if (method.ReturnType is PredefinedTypeSyntax { Keyword.RawKind: (int)SyntaxKind.VoidKeyword })
        {
            EnsureTaskInScope(editor, method);
        }

        editor.ReplaceNode(method, (node, _) => WithAwaitedStatement((MethodDeclarationSyntax)node, statement));
    }

    internal static void EnsureTaskInScope(DocumentEditor editor, SyntaxNode location)
    {
        if (!BindsTask(location, editor.SemanticModel))
        {
            editor.AddUsing(SyntaxFactory.UsingDirective(SyntaxFactory.ParseName("System.Threading.Tasks")));
        }
    }

    internal static MethodDeclarationSyntax WithAwaitedStatement(MethodDeclarationSyntax method, StatementSyntax statement)
    {
        var updated = method switch
        {
            { ExpressionBody.Expression: { } expression } => method.AsBlockBody(SyntaxFactory.ExpressionStatement(expression), statement),
            { Body: { } body } => method.WithBody(body.AddStatements(statement)),
            _ => method,
        };

        if (updated.ReturnType is PredefinedTypeSyntax { Keyword.RawKind: (int)SyntaxKind.VoidKeyword } voidType)
        {
            updated = updated.WithReturnType(TaskName.WithTriviaFrom(voidType));
        }

        return updated.WithAsync();
    }

    private static bool ImplementsInterfaceMember(IMethodSymbol method)
    {
        return method.ContainingType.AllInterfaces
                     .SelectMany(x => x.GetMembers())
                     .Any(x => SymbolEqualityComparer.Default.Equals(method.ContainingType.FindImplementationForInterfaceMember(x), method));
    }

    private static bool BindsTask(SyntaxNode location, SemanticModel semanticModel)
    {
        return semanticModel.GetSpeculativeTypeInfo(location.SpanStart, TaskName, SpeculativeBindingOption.BindAsTypeOrNamespace).Type is INamedTypeSymbol { MetadataName: "Task", ContainingNamespace: { } containingNamespace } &&
               containingNamespace.ToDisplayString() == "System.Threading.Tasks";
    }
}
