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
            var matches = Matches(option, context.Compilation, context.CancellationToken);

            // As for the attribute, an entry on an out or ref parameter is ignored.
            var refKind = RefKindOfMatchedParameter(option, matches);
            if (AssembliesOfNearMatches(matches) is { Length: > 0 } assemblies)
            {
                var effect = refKind == RefKind.None ? " The entry is applied anyway." : string.Empty;
                Report($"'{option.Symbol}' is in {string.Join(", ", assemblies.Select(x => $"'{x}'"))}, which does not start with '{option.Assembly}'.{effect}", option.AssemblySpan);
            }

            switch (refKind)
            {
                case RefKind.Out:
                    Report($"Parameter {option.Parameter} of '{option.Symbol}' is an out parameter, whose value the caller acquires: the entry is ignored.", option.Span);
                    break;
                case RefKind.Ref:
                    Report($"Parameter {option.Parameter} of '{option.Symbol}' is a ref parameter, which passes its value both ways: the entry is ignored.", option.Span);
                    break;
            }
        }

        void Report(string message, TextSpan span)
        {
            var location = Location.Create(context.AdditionalFile.Path, span, text.Lines.GetLinePositionSpan(span));
            context.ReportDiagnostic(Diagnostic.Create(Descriptors.IDISP027OwnershipTransferConfiguration, location, message));
        }
    }

    // The assemblies of the members that match everything but the assembly, null when one matches fully.
    private static string[]? AssembliesOfNearMatches(List<(ISymbol Member, OwnershipTransferOption.MatchKind Kind)> matches)
    {
        if (matches.Any(x => x.Kind == OwnershipTransferOption.MatchKind.Full))
        {
            return null;
        }

        return matches.Select(x => x.Member.ContainingAssembly.Name)
                      .Distinct()
                      .OrderBy(x => x, System.StringComparer.Ordinal)
                      .ToArray();
    }

    // The kind of the first out or ref parameter that the entry names, None when there is none.
    private static RefKind RefKindOfMatchedParameter(OwnershipTransferOption option, List<(ISymbol Member, OwnershipTransferOption.MatchKind Kind)> matches)
    {
        foreach (var (member, _) in matches)
        {
            var parameters = member switch
            {
                IMethodSymbol method => method.Parameters,
                IPropertySymbol property => property.Parameters,
                _ => ImmutableArray<IParameterSymbol>.Empty,
            };
            if (parameters[option.Parameter].RefKind is RefKind.Out or RefKind.Ref)
            {
                return parameters[option.Parameter].RefKind;
            }
        }

        return RefKind.None;
    }

    // The constructors, methods and indexers that the entry matches, fully or but for the assembly.
    private static List<(ISymbol Member, OwnershipTransferOption.MatchKind Kind)> Matches(OwnershipTransferOption option, Compilation compilation, CancellationToken cancellationToken)
    {
        var matches = new List<(ISymbol Member, OwnershipTransferOption.MatchKind Kind)>();
        VisitNamespace(compilation.GlobalNamespace);
        return matches;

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
                if (option.Match(option.Parameter, member) is var kind and not OwnershipTransferOption.MatchKind.None)
                {
                    matches.Add((member, kind));
                }
            }
        }
    }
}
