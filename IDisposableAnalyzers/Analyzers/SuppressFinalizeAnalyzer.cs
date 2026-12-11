namespace IDisposableAnalyzers;

using System.Collections.Immutable;
using Gu.Roslyn.AnalyzerExtensions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
internal class SuppressFinalizeAnalyzer : DiagnosticAnalyzer
{
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = ImmutableArray.Create(
        Descriptors.IDISP024DoNotCallSuppressFinalize);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(start =>
        {
            OwnershipTransfer.Register(start.Compilation, start.Options, start.CancellationToken);
            start.RegisterSyntaxNodeAction(c => Handle(c), SyntaxKind.InvocationExpression);
        });
    }

    private static void Handle(SyntaxNodeAnalysisContext context)
    {
        if (context.Node is InvocationExpressionSyntax { ArgumentList.Arguments: { Count: 1 } arguments } invocation &&
            invocation.IsSymbol(KnownSymbols.GC.SuppressFinalize, context.SemanticModel, context.CancellationToken) &&
            context.SemanticModel.TryGetNamedType(arguments[0].Expression, context.CancellationToken, out var type) &&
            type.IsSealed &&
            !type.TryFindFirstMethodRecursive(x => x.MethodKind == MethodKind.Destructor && x.ContainingType.SpecialType != SpecialType.System_Object, out _))
        {
            context.ReportDiagnostic(
                Diagnostic.Create(
                    Descriptors.IDISP024DoNotCallSuppressFinalize,
                    invocation.GetLocation()));
        }
    }
}
