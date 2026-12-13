namespace IDisposableAnalyzers;

using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Threading;

using Gu.Roslyn.AnalyzerExtensions;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
internal class CreationAnalyzer : DiagnosticAnalyzer
{
    // The expressions that can call a user-defined operator or conversion, which can return a created value.
    private static readonly ImmutableArray<SyntaxKind> OperatorKinds = ImmutableArray.Create(
        SyntaxKind.AddExpression,
        SyntaxKind.SubtractExpression,
        SyntaxKind.MultiplyExpression,
        SyntaxKind.DivideExpression,
        SyntaxKind.ModuloExpression,
        SyntaxKind.LeftShiftExpression,
        SyntaxKind.RightShiftExpression,
        SyntaxKind.UnsignedRightShiftExpression,
        SyntaxKind.BitwiseAndExpression,
        SyntaxKind.BitwiseOrExpression,
        SyntaxKind.ExclusiveOrExpression,
        SyntaxKind.CastExpression);

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = ImmutableArray.Create(
        Descriptors.IDISP004DoNotIgnoreCreated,
        Descriptors.IDISP014UseSingleInstanceOfHttpClient);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(start =>
        {
            OwnershipTransfer.Register(start.Compilation, start.Options, start.CancellationToken);
            start.RegisterSyntaxNodeAction(c => Handle(c), SyntaxKind.ObjectCreationExpression, SyntaxKind.ImplicitObjectCreationExpression, SyntaxKind.InvocationExpression, SyntaxKind.SimpleMemberAccessExpression, SyntaxKind.ConditionalAccessExpression);
            start.RegisterSyntaxNodeAction(c => Handle(c), OperatorKinds);
        });
    }

    private static void Handle(SyntaxNodeAnalysisContext context)
    {
        if (!context.IsExcludedFromAnalysis() &&
            context.ContainingSymbol is { } &&
            ShouldCheck(context) is { } expression)
        {
            if (!ReturnsReceiver(expression, context.SemanticModel, context.CancellationToken) &&
                Disposable.IsCreation(expression, context.SemanticModel, context.CancellationToken) &&
                Disposable.Ignores(expression, context.SemanticModel, context.CancellationToken))
            {
                context.ReportDiagnostic(Diagnostic.Create(Descriptors.IDISP004DoNotIgnoreCreated, context.Node.GetLocation()));
            }

            if (context.Node is BaseObjectCreationExpressionSyntax objectCreation &&
                context.SemanticModel.TryGetType(objectCreation, context.CancellationToken, out var type) &&
                type.IsAssignableTo(KnownSymbols.HttpClient, context.Compilation) &&
                !IsStaticInitializer(objectCreation) &&
                !(IsLazyFactory(objectCreation, context.SemanticModel, context.CancellationToken, out var lazyCreation) && IsStaticInitializer(lazyCreation)) &&
                !IsStaticCtor(context.ContainingSymbol) &&
                !IsCoalesceAssignedToStaticMember(objectCreation, context.SemanticModel, context.CancellationToken))
            {
                context.ReportDiagnostic(Diagnostic.Create(Descriptors.IDISP014UseSingleInstanceOfHttpClient, objectCreation.GetLocation()));
            }
        }
    }

    private static ExpressionSyntax? ShouldCheck(SyntaxNodeAnalysisContext context)
    {
        return context.Node switch
        {
            InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Expression: { } expression, Name.Identifier.ValueText: "Schedule" } }
                when context.SemanticModel.TryGetNamedType(expression, context.CancellationToken, out var type) &&
                     type.IsAssignableTo(KnownSymbols.RxIScheduler, context.SemanticModel.Compilation)
                => null,
            InvocationExpressionSyntax invocation
                => invocation,
            BaseObjectCreationExpressionSyntax objectCreation
                => objectCreation,
            BinaryExpressionSyntax or CastExpressionSyntax
                when context.SemanticModel.GetSymbolSafe(context.Node, context.CancellationToken) is IMethodSymbol { MethodKind: MethodKind.UserDefinedOperator or MethodKind.Conversion }
                => (ExpressionSyntax)context.Node,
            MemberAccessExpressionSyntax { Expression: { } expression }
                when context.SemanticModel.TryGetSymbol(expression, context.CancellationToken, out IPropertySymbol? property) &&
                     Disposable.IsPotentiallyAssignableFrom(property.Type, context.Compilation)
                => expression,
            ConditionalAccessExpressionSyntax { Expression: { } expression }
                when context.SemanticModel.TryGetSymbol(expression, context.CancellationToken, out IPropertySymbol? property) &&
                     Disposable.IsPotentiallyAssignableFrom(property.Type, context.Compilation)
                => expression,
            _ => null,
        };
    }

    // A method that returns its receiver, or ValueTask<T>.AsTask, passes on the created receiver, which is checked itself.
    // This is checked before the search for a creation, which follows the whole chain of calls, so that the search does not start at each link.
    private static bool ReturnsReceiver(ExpressionSyntax expression, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        return expression is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax _ } invocation &&
               Disposable.IsPotentiallyAssignableFrom(invocation, semanticModel, cancellationToken) &&
               (Await.AsTask(invocation, semanticModel, cancellationToken) is not null ||
                Disposable.ReturnsReceiver(invocation, semanticModel, cancellationToken));
    }

    private static bool IsStaticInitializer(ExpressionSyntax objectCreation) => IsStaticFieldInitializer(objectCreation) || IsStaticPropertyInitializer(objectCreation);

    private static bool IsStaticFieldInitializer(ExpressionSyntax objectCreation)
    {
        return objectCreation.Parent is EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax { Parent: VariableDeclarationSyntax { Parent: FieldDeclarationSyntax fieldDeclaration } } } &&
               fieldDeclaration.Modifiers.Any(SyntaxKind.StaticKeyword);
    }

    private static bool IsStaticPropertyInitializer(ExpressionSyntax objectCreation)
    {
        return objectCreation.Parent is EqualsValueClauseSyntax { Parent: PropertyDeclarationSyntax propertyDeclaration } &&
               propertyDeclaration.Modifiers.Any(SyntaxKind.StaticKeyword);
    }

    private static bool IsLazyFactory(BaseObjectCreationExpressionSyntax objectCreation, SemanticModel semanticModel, CancellationToken cancellationToken, [NotNullWhen(true)] out BaseObjectCreationExpressionSyntax? lazyCreation)
    {
        // The factory of a Lazy<T> runs once, so the instance it creates is a single instance when the Lazy<T> is.
        if (FactoryLambda(objectCreation) is { } lambda &&
            lambda.Parent is ArgumentSyntax { Parent: ArgumentListSyntax { Parent: BaseObjectCreationExpressionSyntax candidate } } &&
            semanticModel.GetTypeInfo(candidate, cancellationToken).Type is INamedTypeSymbol { MetadataName: "Lazy`1", ContainingNamespace: { Name: "System", ContainingNamespace.IsGlobalNamespace: true } })
        {
            lazyCreation = candidate;
            return true;
        }

        lazyCreation = null;
        return false;
    }

    private static LambdaExpressionSyntax? FactoryLambda(BaseObjectCreationExpressionSyntax objectCreation)
    {
        return objectCreation.Parent switch
        {
            LambdaExpressionSyntax lambda when lambda.ExpressionBody == objectCreation => lambda,
            ReturnStatementSyntax returnStatement => returnStatement.Ancestors().FirstOrDefault(x => x is AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax) as LambdaExpressionSyntax,
            _ => null,
        };
    }

    // The instance is created only when the static member is null, so it is created once and then shared.
    private static bool IsCoalesceAssignedToStaticMember(ExpressionSyntax objectCreation, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        ExpressionSyntax expression = WalkUpParentheses(objectCreation);
        return expression.Parent switch
        {
            AssignmentExpressionSyntax { RawKind: (int)SyntaxKind.CoalesceAssignmentExpression, Left: { } left } assignment
                when assignment.Right == expression
                => IsStaticMember(left, semanticModel, cancellationToken),
            BinaryExpressionSyntax { RawKind: (int)SyntaxKind.CoalesceExpression, Left: { } left } coalesce
                when coalesce.Right == expression &&
                     WalkUpParentheses(coalesce) is { Parent: AssignmentExpressionSyntax { Left: { } assigned } assignment } top &&
                     assignment.Right == top
                => IsStaticMember(assigned, semanticModel, cancellationToken) &&
                   SymbolEqualityComparer.Default.Equals(semanticModel.GetSymbolInfo(left, cancellationToken).Symbol, semanticModel.GetSymbolInfo(assigned, cancellationToken).Symbol),
            AssignmentExpressionSyntax { RawKind: (int)SyntaxKind.SimpleAssignmentExpression, Left: { } assigned } assignment
                when assignment.Right == expression &&
                     WalkUpParentheses(assignment) is { Parent: BinaryExpressionSyntax { RawKind: (int)SyntaxKind.CoalesceExpression, Left: { } left } coalesce } right &&
                     coalesce.Right == right
                => IsStaticMember(assigned, semanticModel, cancellationToken) &&
                   SymbolEqualityComparer.Default.Equals(semanticModel.GetSymbolInfo(left, cancellationToken).Symbol, semanticModel.GetSymbolInfo(assigned, cancellationToken).Symbol),
            _ => false,
        };
    }

    private static bool IsStaticMember(ExpressionSyntax expression, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        return semanticModel.GetSymbolInfo(expression, cancellationToken).Symbol is IFieldSymbol { IsStatic: true } or IPropertySymbol { IsStatic: true };
    }

    private static ExpressionSyntax WalkUpParentheses(ExpressionSyntax expression)
    {
        while (expression.Parent is ParenthesizedExpressionSyntax parenthesized)
        {
            expression = parenthesized;
        }

        return expression;
    }

    private static bool IsStaticCtor(ISymbol containingSymbol) => containingSymbol is IMethodSymbol { IsStatic: true, MethodKind: MethodKind.SharedConstructor };
}
