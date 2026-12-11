namespace IDisposableAnalyzers;

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
internal class OwnershipTransferAnalyzer : DiagnosticAnalyzer
{
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = ImmutableArray.Create(
        Descriptors.IDISP027OwnershipTransferConfiguration);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterAdditionalFileAction(c => Handle(c));
        context.RegisterSyntaxNodeAction(c => HandleParameter(c), SyntaxKind.Parameter);
    }

    // The value of an out parameter goes to the caller, and a ref parameter passes it both ways: the attribute is ignored on both.
    private static void HandleParameter(SyntaxNodeAnalysisContext context)
    {
        if (context.Node is ParameterSyntax { AttributeLists.Count: > 0 } parameterSyntax &&
            context.SemanticModel.GetDeclaredSymbol(parameterSyntax, context.CancellationToken) is { RefKind: RefKind.Out or RefKind.Ref } parameter)
        {
            foreach (var attribute in parameter.GetAttributes())
            {
                if (OwnershipTransfer.IsAcquireOwnership(attribute) &&
                    attribute.ApplicationSyntaxReference is { } reference &&
                    parameterSyntax.Span.Contains(reference.Span))
                {
                    var message = parameter.RefKind == RefKind.Out
                        ? "The caller acquires ownership of the value of an out parameter: remove [AcquireOwnership]."
                        : "A ref parameter passes its value both ways: [AcquireOwnership] is ignored.";
                    context.ReportDiagnostic(Diagnostic.Create(Descriptors.IDISP027OwnershipTransferConfiguration, reference.GetSyntax(context.CancellationToken).GetLocation(), message));
                }
            }
        }
    }

    private static void Handle(AdditionalFileAnalysisContext context)
    {
        // Only the first configuration file is used, as in the first version of the feature.
        if (context.Options.AdditionalFiles.FirstOrDefault(x => OwnershipTransferConfiguration.IsConfigurationFile(x)) is not { } file ||
            file.Path != context.AdditionalFile.Path ||
            context.AdditionalFile.GetText(context.CancellationToken) is not { } text)
        {
            return;
        }

        var configuration = OwnershipTransferConfiguration.Read(text.ToString());
        foreach (var problem in configuration.Problems)
        {
            Report(problem.Message, problem.Span);
        }

        foreach (var option in configuration.Options)
        {
            if (AssembliesOfNearMatches(option, context.Compilation, context.CancellationToken) is { Length: > 0 } assemblies)
            {
                Report($"'{option.Symbol}' is in {string.Join(", ", assemblies.Select(x => $"'{x}'"))}, which does not start with '{option.Assembly}'. The entry is applied anyway.", option.AssemblySpan);
            }
        }

        void Report(string message, TextSpan span)
        {
            var location = Location.Create(context.AdditionalFile.Path, span, text.Lines.GetLinePositionSpan(span));
            context.ReportDiagnostic(Diagnostic.Create(Descriptors.IDISP027OwnershipTransferConfiguration, location, message));
        }
    }

    // The assemblies of the members that match everything but the assembly, empty when one matches fully.
    private static string[]? AssembliesOfNearMatches(OwnershipTransferOption option, Compilation compilation, CancellationToken cancellationToken)
    {
        var assemblies = new SortedSet<string>(System.StringComparer.Ordinal);
        var hasFullMatch = false;
        VisitNamespace(compilation.GlobalNamespace);
        return hasFullMatch ? null : assemblies.ToArray();

        void VisitNamespace(INamespaceSymbol ns)
        {
            cancellationToken.ThrowIfCancellationRequested();
            foreach (var child in ns.GetNamespaceMembers())
            {
                VisitNamespace(child);
            }

            if (option.Namespace.EndsWith(ns.Name, System.StringComparison.Ordinal))
            {
                foreach (var type in ns.GetTypeMembers())
                {
                    VisitType(type);
                }
            }
        }

        void VisitType(INamedTypeSymbol type)
        {
            if (type.Name == option.Type)
            {
                foreach (var member in type.GetMembers())
                {
                    switch (member)
                    {
                        case IMethodSymbol method:
                            Check(method, method.Parameters.Length);
                            if (method.IsExtensionMethod &&
                                method.ReduceExtensionMethod(method.Parameters[0].Type) is { } reduced)
                            {
                                Check(reduced, reduced.Parameters.Length);
                            }

                            break;
                        case IPropertySymbol { IsIndexer: true } indexer:
                            Check(indexer, indexer.Parameters.Length);
                            break;
                    }
                }
            }

            foreach (var nested in type.GetTypeMembers())
            {
                VisitType(nested);
            }
        }

        void Check(ISymbol member, int parameterCount)
        {
            if (option.Parameter >= 0 &&
                option.Parameter < parameterCount)
            {
                switch (option.Match(option.Parameter, member))
                {
                    case OwnershipTransferOption.MatchKind.Full:
                        hasFullMatch = true;
                        break;
                    case OwnershipTransferOption.MatchKind.AllButAssembly:
                        assemblies.Add(member.ContainingAssembly.Name);
                        break;
                }
            }
        }
    }
}
