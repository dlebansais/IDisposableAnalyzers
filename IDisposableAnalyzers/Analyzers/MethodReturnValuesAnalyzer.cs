namespace IDisposableAnalyzers;

using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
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
        context.RegisterSyntaxNodeAction(c => Handle(c), SyntaxKind.MethodDeclaration, SyntaxKind.GetAccessorDeclaration, SyntaxKind.PropertyDeclaration, SyntaxKind.IndexerDeclaration);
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
        bool IsCachedWhenCreated(ExpressionSyntax expression)
        {
            return expression.Parent is AssignmentExpressionSyntax { Left: { } left } assignment &&
                   assignment.Right == expression &&
                   IsCachedInMember(left);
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
