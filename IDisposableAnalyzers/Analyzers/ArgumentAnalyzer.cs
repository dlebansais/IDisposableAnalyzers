namespace IDisposableAnalyzers;

using System.Collections.Immutable;
using System.Threading;

using Gu.Roslyn.AnalyzerExtensions;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
internal class ArgumentAnalyzer : DiagnosticAnalyzer
{
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = ImmutableArray.Create(
        Descriptors.IDISP001DisposeCreated,
        Descriptors.IDISP003DisposeBeforeReassigning);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(start =>
        {
            OwnershipTransfer.Register(start.Compilation, start.Options, start.CancellationToken);
            start.RegisterSyntaxNodeAction(c => Handle(c), SyntaxKind.Argument);
        });
    }

    private static void Handle(SyntaxNodeAnalysisContext context)
    {
        if (!context.IsExcludedFromAnalysis() &&
            context.Node is ArgumentSyntax { Parent: ArgumentListSyntax { Parent: InvocationExpressionSyntax invocation } } argument &&
            argument.RefOrOutKeyword.IsEither(SyntaxKind.RefKeyword, SyntaxKind.OutKeyword) &&
            IsCreation(argument, context.SemanticModel, context.CancellationToken) &&
            context.SemanticModel.TryGetSymbol(argument.Expression, context.CancellationToken, out var symbol))
        {
            if (symbol.Kind == SymbolKind.Discard ||
                (LocalOrParameter.TryCreate(symbol, out var localOrParameter) &&
                 Disposable.ShouldDispose(localOrParameter, argument, context.SemanticModel, context.CancellationToken)))
            {
                context.ReportDiagnostic(Diagnostic.Create(Descriptors.IDISP001DisposeCreated, argument.GetLocation()));
            }

            if (Disposable.IsAssignedWithCreated(symbol, invocation, context.SemanticModel, context.CancellationToken) &&
                !Disposable.IsDisposedBefore(symbol, invocation, context.SemanticModel, context.CancellationToken) &&
                !Disposable.IsHandedOffBefore(symbol, argument.Expression, invocation, context.SemanticModel, context.CancellationToken))
            {
                context.ReportDiagnostic(Diagnostic.Create(Descriptors.IDISP003DisposeBeforeReassigning, argument.GetLocation()));
            }
        }
        else if (!context.IsExcludedFromAnalysis() &&
                 context.Node is ArgumentSyntax { Parent: ArgumentListSyntax { Parent: InvocationExpressionSyntax exchange } } location &&
                 IsDiscardedExchangeOfCreated(location, exchange, context.SemanticModel, context.CancellationToken) &&
                 context.SemanticModel.TryGetSymbol(location.Expression, context.CancellationToken, out var exchangedSymbol) &&
                 Disposable.IsAssignedWithCreated(exchangedSymbol, exchange, context.SemanticModel, context.CancellationToken) &&
                 !AssignmentAnalyzer.IsPreviousValueHandled(exchangedSymbol, location.Expression, exchange, context.SemanticModel, context.CancellationToken))
        {
            context.ReportDiagnostic(Diagnostic.Create(Descriptors.IDISP003DisposeBeforeReassigning, location.GetLocation()));
        }
    }

    // Interlocked.Exchange(ref location, created) whose result is not used loses the previous value of location, like an assignment.
    // Interlocked.CompareExchange is not handled, it assigns only when location holds the comparand.
    private static bool IsDiscardedExchangeOfCreated(ArgumentSyntax location, InvocationExpressionSyntax invocation, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        return location.RefOrOutKeyword.IsKind(SyntaxKind.RefKeyword) &&
               IsDiscarded(invocation) &&
               semanticModel.TryGetSymbol(invocation, cancellationToken, out var method) &&
               method is { MetadataName: "Exchange" } &&
               InterlockedExchange.TryGetArguments(method, invocation, out var exchanged, out var value) &&
               exchanged == location &&
               Disposable.IsCreation(value.Expression, semanticModel, cancellationToken);

        bool IsDiscarded(InvocationExpressionSyntax candidate)
        {
            return candidate.Parent switch
            {
                ExpressionStatementSyntax => true,
                AssignmentExpressionSyntax { Left: IdentifierNameSyntax { Identifier.ValueText: "_" } left, Parent: ExpressionStatementSyntax }
                    => semanticModel.GetSymbolInfo(left, cancellationToken).Symbol is IDiscardSymbol,
                _ => false,
            };
        }
    }

    private static bool IsCreation(ArgumentSyntax candidate, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        if (candidate.Parent is ArgumentListSyntax { Parent: InvocationExpressionSyntax invocation } &&
            semanticModel.TryGetSymbol(invocation, cancellationToken, out var method) &&
            method.ContainingType != KnownSymbols.Interlocked &&
            method.TryFindParameter(candidate, out var parameter) &&
            Disposable.IsPotentiallyAssignableFrom(parameter.Type, semanticModel.Compilation))
        {
            using var walker = AssignedValueWalker.Borrow(candidate.Expression, semanticModel, cancellationToken);
            using var recursive = RecursiveValues.Borrow(walker.Values, semanticModel, cancellationToken);
            return Disposable.IsAnyCreation(recursive, semanticModel, cancellationToken) &&
                  !Disposable.IsAnyCachedOrInjected(recursive, semanticModel, cancellationToken);
        }

        return false;
    }
}
