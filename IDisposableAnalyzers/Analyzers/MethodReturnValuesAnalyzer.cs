namespace IDisposableAnalyzers;

using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Gu.Roslyn.AnalyzerExtensions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
internal class MethodReturnValuesAnalyzer : DiagnosticAnalyzer
{
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = ImmutableArray.Create(
        Descriptors.IDISP015DoNotReturnCachedAndCreated);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(start =>
        {
            OwnershipTransfer.Register(start.Compilation, start.Options, start.CancellationToken);
            start.RegisterSyntaxNodeAction(c => Handle(c), SyntaxKind.MethodDeclaration, SyntaxKind.GetAccessorDeclaration, SyntaxKind.PropertyDeclaration, SyntaxKind.IndexerDeclaration);
        });
    }

    private static void Handle(SyntaxNodeAnalysisContext context)
    {
        if (TryGetReturnType(context, out var returnType, out var location) &&
            Disposable.IsAssignableFrom(returnType, context.Compilation))
        {
            using var walker = ReturnValueWalker.Borrow(context.Node, ReturnValueSearch.RecursiveInside, context.SemanticModel, context.CancellationToken);
            if (walker.Values.TryFirst<ExpressionSyntax>(x => IsCreated(x) && !IsCachedWhenCreated(x), out _) &&
                walker.Values.TryFirst<ExpressionSyntax>(x => (IsCachedOrInjected(x) || IsCachedInMember(x)) && !IsNop(x), out _))
            {
                context.ReportDiagnostic(Diagnostic.Create(Descriptors.IDISP015DoNotReturnCachedAndCreated, location));
            }
        }

        bool IsCreated(ExpressionSyntax expression)
        {
            return Disposable.IsCreation(expression, context.SemanticModel, context.CancellationToken);
        }

        bool IsCachedOrInjected(ExpressionSyntax expression)
        {
            return Disposable.IsCachedOrInjected(expression, expression, context.SemanticModel, context.CancellationToken);
        }

        // A field or an auto-property holds an instance that outlives the call, whether injected or created by the class.
        bool IsCachedInMember(ExpressionSyntax expression)
        {
            return context.SemanticModel.TryGetSymbol(expression, context.CancellationToken, out var symbol) &&
                   symbol switch
                   {
                       IFieldSymbol => true,
                       IPropertySymbol property => property.IsAutoProperty(),
                       _ => false,
                   };
        }

        // A value created and assigned to a member, as in this.x ?? (this.x = new X()), is returned cached.
        // So is a value created in a local that is then assigned to a member, as in var x = new X(); this.x = x; return x;.
        bool IsCachedWhenCreated(ExpressionSyntax expression)
        {
            return expression.Parent switch
            {
                AssignmentExpressionSyntax { Left: { } left } assignment
                    when assignment.Right == expression
                    => IsCachedInMember(left) ||
                       (context.SemanticModel.TryGetSymbol(left, context.CancellationToken, out var symbol) && IsLocalCachedInMember(symbol, assignment)),
                EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax declarator }
                    => context.SemanticModel.GetDeclaredSymbol(declarator, context.CancellationToken) is ILocalSymbol local &&
                       IsLocalCachedInMember(local, declarator),
                _ => false,
            };
        }

        // The member assignment must follow the creation in the same function, with no other assignment to the local in between,
        // so that the member holds this creation and not an earlier or a later one.
        bool IsLocalCachedInMember(ISymbol symbol, SyntaxNode creationSite)
        {
            if (symbol is not ILocalSymbol local)
            {
                return false;
            }

            foreach (var assignment in context.Node.DescendantNodes().OfType<AssignmentExpressionSyntax>())
            {
                if (assignment.IsKind(SyntaxKind.SimpleAssignmentExpression) &&
                    assignment.SpanStart >= creationSite.Span.End &&
                    IsLocal(assignment.Right, local) &&
                    IsCachedInMember(assignment.Left) &&
                    EnclosingFunction(assignment) == EnclosingFunction(creationSite) &&
                    !IsAssignedBetween(local, creationSite, assignment))
                {
                    return true;
                }
            }

            return false;
        }

        bool IsLocal(ExpressionSyntax expression, ILocalSymbol local)
        {
            return expression is IdentifierNameSyntax identifierName &&
                   identifierName.Identifier.ValueText == local.Name &&
                   SymbolEqualityComparer.Default.Equals(context.SemanticModel.GetSymbolInfo(identifierName, context.CancellationToken).Symbol, local);
        }

        bool IsAssignedBetween(ILocalSymbol local, SyntaxNode creationSite, SyntaxNode memberAssignment)
        {
            return context.Node.DescendantNodes()
                               .OfType<AssignmentExpressionSyntax>()
                               .Any(x => x.SpanStart >= creationSite.Span.End &&
                                         x.SpanStart < memberAssignment.SpanStart &&
                                         IsLocal(x.Left, local));
        }

        SyntaxNode EnclosingFunction(SyntaxNode node)
        {
            return node.Ancestors().FirstOrDefault(x => x == context.Node || x is AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax) ?? context.Node;
        }

        bool IsNop(ExpressionSyntax expression)
        {
            return Disposable.IsNop(expression, context.SemanticModel, context.CancellationToken);
        }
    }

    private static bool TryGetReturnType(SyntaxNodeAnalysisContext context, [NotNullWhen(true)] out ITypeSymbol? returnType, [NotNullWhen(true)] out Location? location)
    {
        switch (context.Node)
        {
            case MethodDeclarationSyntax methodDeclaration
                when context.ContainingSymbol is IMethodSymbol method:
                returnType = method.ReturnType;
                location = methodDeclaration.Identifier.GetLocation();
                return true;
            case AccessorDeclarationSyntax accessor
                when context.ContainingSymbol is IMethodSymbol getter:
                returnType = getter.ReturnType;
                location = accessor.Keyword.GetLocation();
                return true;
            case PropertyDeclarationSyntax { ExpressionBody: { } } propertyDeclaration
                when context.ContainingSymbol is IPropertySymbol property:
                returnType = property.Type;
                location = propertyDeclaration.Identifier.GetLocation();
                return true;
            case IndexerDeclarationSyntax { ExpressionBody: { } } indexerDeclaration
                when context.ContainingSymbol is IPropertySymbol indexer:
                returnType = indexer.Type;
                location = indexerDeclaration.ThisKeyword.GetLocation();
                return true;
            default:
                returnType = null;
                location = null;
                return false;
        }
    }
}
