namespace IDisposableAnalyzers;

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;

using Gu.Roslyn.AnalyzerExtensions;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
internal class ReturnValueAnalyzer : DiagnosticAnalyzer
{
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = ImmutableArray.Create(
        Descriptors.IDISP005ReturnTypeShouldBeIDisposable,
        Descriptors.IDISP011DontReturnDisposed,
        Descriptors.IDISP012PropertyShouldNotReturnCreated,
        Descriptors.IDISP013AwaitInUsing);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(start =>
        {
            OwnershipTransfer.Register(start.Compilation, start.Options, start.CancellationToken);
            start.RegisterSyntaxNodeAction(c => HandleReturnValue(c), SyntaxKind.ReturnStatement);
            start.RegisterSyntaxNodeAction(c => HandleArrow(c), SyntaxKind.ArrowExpressionClause);
            start.RegisterSyntaxNodeAction(c => HandleLambda(c), SyntaxKind.ParenthesizedLambdaExpression);
            start.RegisterSyntaxNodeAction(c => HandleLambda(c), SyntaxKind.SimpleLambdaExpression);
        });
    }

    private static void HandleReturnValue(SyntaxNodeAnalysisContext context)
    {
        if (!context.IsExcludedFromAnalysis() &&
            context.ContainingSymbol is { } &&
            !IsIgnored(context.ContainingSymbol) &&
            context.Node is ReturnStatementSyntax { Expression: { } expression })
        {
            HandleReturnValue(context, expression);
        }
    }

    private static void HandleArrow(SyntaxNodeAnalysisContext context)
    {
        if (!context.IsExcludedFromAnalysis() &&
            context.ContainingSymbol is { } &&
            !IsIgnored(context.ContainingSymbol) &&
            context.Node is ArrowExpressionClauseSyntax { Expression: { } expression })
        {
            HandleReturnValue(context, expression);
        }
    }

    private static void HandleLambda(SyntaxNodeAnalysisContext context)
    {
        if (!context.IsExcludedFromAnalysis() &&
            context.ContainingSymbol is { } &&
            !IsIgnored(context.ContainingSymbol) &&
            context.Node is LambdaExpressionSyntax { Body: ExpressionSyntax expression } lambda &&
            ShouldHandle())
        {
            HandleReturnValue(context, expression);
        }

        bool ShouldHandle()
        {
            return lambda switch
            {
                { Parent: ArgumentSyntax } => Disposable.Ignores(lambda, context.SemanticModel, context.CancellationToken),
                _ => true,
            };
        }
    }

    private static bool IsReturnedByPropertyGetter(ExpressionSyntax returnValue)
    {
        foreach (var ancestor in returnValue.Ancestors())
        {
            switch (ancestor)
            {
                case AnonymousFunctionExpressionSyntax _:
                case LocalFunctionStatementSyntax _:
                    return false;
                case AccessorDeclarationSyntax accessor:
                    return accessor.IsKind(SyntaxKind.GetAccessorDeclaration);
                case ArrowExpressionClauseSyntax { Parent: BasePropertyDeclarationSyntax _ }:
                    return true;
            }
        }

        return false;
    }

    private static void HandleReturnValue(SyntaxNodeAnalysisContext context, ExpressionSyntax returnValue)
    {
        if (Disposable.IsCreation(returnValue, context.SemanticModel, context.CancellationToken) &&
            context.SemanticModel.TryGetSymbol(returnValue, context.CancellationToken, out var returnedSymbol))
        {
            if (IsUsing(returnedSymbol, context.CancellationToken) ||
                IsDisposedInFinally(returnedSymbol, returnValue, context.SemanticModel, context.CancellationToken) ||
                Disposable.IsDisposedBefore(returnedSymbol, returnValue, context.SemanticModel, context.CancellationToken))
            {
                context.ReportDiagnostic(Diagnostic.Create(Descriptors.IDISP011DontReturnDisposed, returnValue.GetLocation()));
            }
            else
            {
                ReportReturnedCreation(context, returnValue);
            }
        }
        else if (Branching(returnValue) is { } branching &&
                 Disposable.IsCreation(branching, context.SemanticModel, context.CancellationToken))
        {
            // A conditional or switch expression has no symbol, but the value of one of its branches is created.
            var isCreatedAndNotDisposed = false;
            foreach (var branch in Branches(branching))
            {
                if (Disposable.IsCreation(branch, context.SemanticModel, context.CancellationToken))
                {
                    if (IsDisposedBranch(context, branch))
                    {
                        context.ReportDiagnostic(Diagnostic.Create(Descriptors.IDISP011DontReturnDisposed, branch.GetLocation()));
                    }
                    else
                    {
                        isCreatedAndNotDisposed = true;
                    }
                }
            }

            if (isCreatedAndNotDisposed)
            {
                ReportReturnedCreation(context, returnValue);
            }
        }
        else if (returnValue is InvocationExpressionSyntax { ArgumentList.Arguments: { } arguments } invocation &&
                 context.ContainingSymbol is { ContainingType: { } containingType })
        {
            foreach (var argument in arguments)
            {
                if (argument is { Expression: { } expression } &&
                    Disposable.IsCreation(expression, context.SemanticModel, context.CancellationToken) &&
                    context.SemanticModel.TryGetSymbol(expression, context.CancellationToken, out var argumentSymbol))
                {
                    if (IsUsing(argumentSymbol, context.CancellationToken) ||
                        Disposable.IsDisposedBefore(argumentSymbol, expression, context.SemanticModel, context.CancellationToken))
                    {
                        if (IsLazyEnumerable(invocation, containingType, context.SemanticModel, context.CancellationToken))
                        {
                            context.ReportDiagnostic(Diagnostic.Create(Descriptors.IDISP011DontReturnDisposed, argument.GetLocation()));
                        }
                    }
                }
            }
        }

        if (ReturnType(context)?.IsAwaitable() == true &&
            IsInUsing(returnValue) &&
            !returnValue.TryFirstAncestorOrSelf<AwaitExpressionSyntax>(out _) &&
            ShouldAwait(context, returnValue))
        {
            context.ReportDiagnostic(Diagnostic.Create(Descriptors.IDISP013AwaitInUsing, returnValue.GetLocation()));
        }

        static bool ShouldAwait(SyntaxNodeAnalysisContext context, ExpressionSyntax returnValue)
        {
            if (context.SemanticModel.GetType(returnValue, context.CancellationToken)?.IsAwaitable() == true)
            {
                if (returnValue.TryFirstAncestor(out InvocationExpressionSyntax? ancestor) &&
                    ancestor.TryGetMethodName(out var ancestorName) &&
                    ancestorName is "ThrowsAsync" or "Setup" or "Verify")
                {
                    return false;
                }

                if (IsStaticReadonlyMember(context, returnValue))
                {
                    return false;
                }

                return returnValue switch
                {
                    InvocationExpressionSyntax invocation
                        => !(invocation.IsSymbol(KnownSymbols.Task.FromResult,         context.SemanticModel, context.CancellationToken)
                             || invocation.IsSymbol(KnownSymbols.ValueTask.FromResult, context.SemanticModel, context.CancellationToken)),
                    MemberAccessExpressionSyntax { Name.Identifier.ValueText: "CompletedTask" } memberAccess
                        => !(memberAccess.IsSymbol(KnownSymbols.Task.CompletedTask,         context.SemanticModel, context.CancellationToken)
                             || memberAccess.IsSymbol(KnownSymbols.ValueTask.CompletedTask, context.SemanticModel, context.CancellationToken)),
                    ParenthesizedExpressionSyntax parenthesized
                        => ShouldAwait(context, parenthesized.Expression),
                    ConditionalExpressionSyntax conditional
                        => ShouldAwait(context, conditional.WhenTrue) || ShouldAwait(context, conditional.WhenFalse),
                    SwitchExpressionSyntax switchExpression
                        => switchExpression.Arms.Any(x => ShouldAwait(context, x.Expression)),
                    DefaultExpressionSyntax => false,
                    LiteralExpressionSyntax => false,
                    BaseObjectCreationExpressionSyntax objectCreation
                        => objectCreation.ArgumentList?.Arguments.Any(x => ShouldAwait(context, x.Expression)) == true,
                    _ => true,
                };
            }

            return false;
        }

        // A task that a static member got when its type was initialized does not use what the method creates.
        static bool IsStaticReadonlyMember(SyntaxNodeAnalysisContext context, ExpressionSyntax returnValue)
        {
            return returnValue is IdentifierNameSyntax or MemberAccessExpressionSyntax &&
                   context.SemanticModel.TryGetSymbol(returnValue, context.CancellationToken, out var symbol) &&
                   symbol is IFieldSymbol { IsStatic: true, IsReadOnly: true } or
                             IPropertySymbol { IsStatic: true, IsReadOnly: true, IsAbstract: false } &&
                   (symbol is not IPropertySymbol property || property.IsAutoProperty());
        }
    }

    private static void ReportReturnedCreation(SyntaxNodeAnalysisContext context, ExpressionSyntax returnValue)
    {
        if (IsReturnedByPropertyGetter(returnValue))
        {
            context.ReportDiagnostic(Diagnostic.Create(Descriptors.IDISP012PropertyShouldNotReturnCreated, returnValue.GetLocation()));
        }

        if (!IsDisposableReturnTypeOrIgnored(ReturnType(context), context.Compilation) &&
            !IsReturnTypeImposed(context))
        {
            context.ReportDiagnostic(Diagnostic.Create(Descriptors.IDISP005ReturnTypeShouldBeIDisposable, returnValue.GetLocation()));
        }
    }

    private static bool IsReturnTypeImposed(SyntaxNodeAnalysisContext context)
    {
        // An override or an interface implementation cannot change the return type it inherits.
        if (context.Node.FirstAncestorOrSelf<AnonymousFunctionExpressionSyntax>() is not null ||
            context.Node.TryFirstAncestor(out LocalFunctionStatementSyntax? _))
        {
            return false;
        }

        return context.ContainingSymbol switch
        {
            IMethodSymbol { AssociatedSymbol: IPropertySymbol property } => IsImposed(property),
            { } symbol => IsImposed(symbol),
            _ => false,
        };

        static bool IsImposed(ISymbol symbol)
        {
            if (symbol.IsOverride)
            {
                return true;
            }

            if (symbol is IMethodSymbol { ExplicitInterfaceImplementations.IsEmpty: false } or
                          IPropertySymbol { ExplicitInterfaceImplementations.IsEmpty: false })
            {
                return true;
            }

            foreach (var @interface in symbol.ContainingType.AllInterfaces)
            {
                foreach (var member in @interface.GetMembers(symbol.Name))
                {
                    if (SymbolEqualityComparer.Default.Equals(symbol.ContainingType.FindImplementationForInterfaceMember(member), symbol))
                    {
                        return true;
                    }
                }
            }

            return false;
        }
    }

    private static ExpressionSyntax? Branching(ExpressionSyntax expression)
    {
        return expression switch
        {
            ParenthesizedExpressionSyntax { Expression: { } inner } => Branching(inner),
            ConditionalExpressionSyntax or SwitchExpressionSyntax => expression,
            _ => null,
        };
    }

    private static IEnumerable<ExpressionSyntax> Branches(ExpressionSyntax expression)
    {
        switch (expression)
        {
            case ParenthesizedExpressionSyntax { Expression: { } inner }:
                return Branches(inner);
            case ConditionalExpressionSyntax { WhenTrue: { } whenTrue, WhenFalse: { } whenFalse }:
                return Branches(whenTrue).Concat(Branches(whenFalse));
            case SwitchExpressionSyntax { Arms: { } arms }:
                return arms.SelectMany(x => Branches(x.Expression));
            default:
                return [expression];
        }
    }

    private static bool IsDisposedBranch(SyntaxNodeAnalysisContext context, ExpressionSyntax branch)
    {
        return context.SemanticModel.TryGetSymbol(branch, context.CancellationToken, out var symbol) &&
               (IsUsing(symbol, context.CancellationToken) ||
                IsDisposedInFinally(symbol, branch, context.SemanticModel, context.CancellationToken) ||
                Disposable.IsDisposedBefore(symbol, branch, context.SemanticModel, context.CancellationToken));
    }

    private static bool IsInUsing(SyntaxNode node)
    {
        // A local function or a lambda has its own scope: returning from it does not leave a using of the enclosing member.
        var function = node.Ancestors().FirstOrDefault(x => x is LocalFunctionStatementSyntax or AnonymousFunctionExpressionSyntax);
        if (node.TryFirstAncestor<UsingStatementSyntax>(out var usingStatement) &&
            IsInScope(usingStatement))
        {
            return usingStatement.Statement.Contains(node);
        }

        if (node.TryFirstAncestor<BlockSyntax>(out var block) &&
            IsInScope(block))
        {
            foreach (var statement in block.Statements)
            {
                if (statement.SpanStart >= node.SpanStart)
                {
                    break;
                }

                if (statement is LocalDeclarationStatementSyntax { UsingKeyword.ValueText: "using" })
                {
                    return true;
                }
            }

            return block.Parent is not LocalFunctionStatementSyntax &&
                   node.Parent != null &&
                   IsInUsing(node.Parent);
        }

        return false;

        bool IsInScope(SyntaxNode ancestor) => function is null || function.Contains(ancestor);
    }

    private static bool IsDisposedInFinally(ISymbol symbol, ExpressionSyntax returnValue, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        // A finally block runs after the return value is evaluated and before the caller gets it.
        // Only a dispose that is a statement of the finally block itself is certain to run.
        foreach (var ancestor in returnValue.Ancestors())
        {
            switch (ancestor)
            {
                case AnonymousFunctionExpressionSyntax _:
                case LocalFunctionStatementSyntax _:
                case BaseMethodDeclarationSyntax _:
                case AccessorDeclarationSyntax _:
                    return false;
                case TryStatementSyntax { Finally.Block: { } finallyBlock }
                    when !finallyBlock.Contains(returnValue) &&
                         IsDisposedIn(finallyBlock):
                    return true;
            }
        }

        return false;

        bool IsDisposedIn(BlockSyntax finallyBlock)
        {
            foreach (var statement in finallyBlock.Statements)
            {
                if (statement is ExpressionStatementSyntax { Expression: { } expression } &&
                    Invocation(expression) is { } disposeInvocation &&
                    DisposeCall.MatchAny(disposeInvocation, semanticModel, cancellationToken) is { } dispose &&
                    dispose.IsDisposing(symbol, semanticModel, cancellationToken))
                {
                    return true;
                }

                if (IsAssigning(statement))
                {
                    return false;
                }
            }

            return false;
        }

        static InvocationExpressionSyntax? Invocation(ExpressionSyntax expression)
        {
            return expression switch
            {
                InvocationExpressionSyntax invocation => invocation,
                ConditionalAccessExpressionSyntax { WhenNotNull: InvocationExpressionSyntax invocation } => invocation,
                _ => null,
            };
        }

        bool IsAssigning(StatementSyntax statement)
        {
            using var walker = AssignmentWalker.Borrow(statement);
            foreach (var assignment in walker.Assignments)
            {
                if (semanticModel.TryGetSymbol(assignment.Left, cancellationToken, out var assigned) &&
                    SymbolComparer.Equal(assigned, symbol))
                {
                    return true;
                }
            }

            return false;
        }
    }

    private static bool IsUsing(ISymbol symbol, CancellationToken cancellationToken)
    {
        if (symbol.TrySingleDeclaration<SyntaxNode>(cancellationToken, out var declaration))
        {
            return declaration switch
            {
                { Parent.Parent: UsingStatementSyntax } => true,
                { Parent.Parent: LocalDeclarationStatementSyntax { UsingKeyword.ValueText: "using" } } => true,
                _ => false,
            };
        }

        return false;
    }

    private static bool IsLazyEnumerable(InvocationExpressionSyntax invocation, INamedTypeSymbol containingType, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        using var recursion = Recursion.Borrow(containingType, semanticModel, cancellationToken);
        return IsLazyEnumerable(invocation, recursion);
    }

    private static bool IsLazyEnumerable(InvocationExpressionSyntax invocation, Recursion recursion)
    {
        if (recursion.Target(invocation) is { Symbol: IMethodSymbol method, Declaration: { } declaration } &&
            method.ReturnType.IsAssignableTo(KnownSymbols.IEnumerable, recursion.SemanticModel.Compilation))
        {
            using var yieldWalker = YieldStatementWalker.Borrow(declaration);
            if (yieldWalker.YieldStatements.Count > 0)
            {
                return true;
            }

            using var walker = ReturnValueWalker.Borrow(declaration, ReturnValueSearch.Member, recursion.SemanticModel, recursion.CancellationToken);
            foreach (var returnValue in walker.Values)
            {
                if (returnValue is InvocationExpressionSyntax nestedInvocation)
                {
                    if (IsLazyEnumerable(nestedInvocation, recursion))
                    {
                        return true;
                    }
                }
            }
        }

        return false;
    }

    private static bool IsDisposableReturnTypeOrIgnored(ITypeSymbol? type, Compilation compilation)
    {
        if (type is null ||
            type == KnownSymbols.Void)
        {
            return true;
        }

        if (Disposable.IsAssignableFrom(type, compilation))
        {
            return true;
        }

        if (type == KnownSymbols.IAsyncDisposable)
        {
            return true;
        }

        if (type == KnownSymbols.IEnumerator)
        {
            return true;
        }

        if (type == KnownSymbols.Task)
        {
            return type is INamedTypeSymbol { IsGenericType: true } namedType &&
                   Disposable.IsAssignableFrom(namedType.TypeArguments[0], compilation);
        }

        if (type == KnownSymbols.ValueTaskOfT)
        {
            return type is INamedTypeSymbol { IsGenericType: true } namedType &&
                   Disposable.IsAssignableFrom(namedType.TypeArguments[0], compilation);
        }

        if (type == KnownSymbols.Func)
        {
            return type is INamedTypeSymbol { IsGenericType: true } namedType &&
                   Disposable.IsAssignableFrom(namedType.TypeArguments[namedType.TypeArguments.Length - 1], compilation);
        }

        return false;
    }

    private static bool IsIgnored(ISymbol symbol)
    {
        if (symbol is IMethodSymbol method)
        {
            return method == KnownSymbols.IEnumerable.GetEnumerator;
        }

        return false;
    }

    private static ITypeSymbol? ReturnType(SyntaxNodeAnalysisContext context)
    {
        if (context.Node.FirstAncestorOrSelf<AnonymousFunctionExpressionSyntax>() is { } lambda)
        {
            var method = context.SemanticModel.GetSymbolSafe(lambda, context.CancellationToken) as IMethodSymbol;
            return method?.ReturnType;
        }

        if (context.Node.TryFirstAncestor(out LocalFunctionStatementSyntax? local))
        {
            var method = context.SemanticModel.GetDeclaredSymbol(local, context.CancellationToken) as IMethodSymbol;
            return method?.ReturnType;
        }

        return context switch
        {
            { ContainingSymbol: IFieldSymbol field } => field.Type,
            { ContainingSymbol: IPropertySymbol property } => property.Type,
            { ContainingSymbol: IMethodSymbol method } => method.ReturnType,
            _ => null,
        };
    }
}
