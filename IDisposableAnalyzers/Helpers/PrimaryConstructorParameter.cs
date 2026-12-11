namespace IDisposableAnalyzers;

using System.Linq;
using System.Threading;

using Gu.Roslyn.AnalyzerExtensions;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

/// <summary>
/// A parameter of a primary constructor that a member of the type uses is captured: the compiler stores it in the instance, like a field.
/// </summary>
internal static class PrimaryConstructorParameter
{
    /// <summary>
    /// Gets whether the parameter is captured and is the only storage of its value: the type does not give it to the base type, to another object or to a member that is checked instead.
    /// </summary>
    internal static bool IsOnlyCaptured(IParameterSymbol parameter, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        var isCaptured = false;
        foreach (var reference in parameter.ContainingType.DeclaringSyntaxReferences)
        {
            using var walker = UsagesWalker.Borrow(parameter, reference.GetSyntax(cancellationToken), semanticModel, cancellationToken);
            foreach (var usage in walker.Usages)
            {
                if (IsInNameof(usage))
                {
                    continue;
                }

                if (IsCapture(usage))
                {
                    isCaptured = true;
                    if (IsStoredElsewhere(usage, parameter.ContainingType, semanticModel, cancellationToken))
                    {
                        return false;
                    }
                }
                else if (!IsReceiver(usage))
                {
                    return false;
                }
            }
        }

        return isCaptured;
    }

    /// <summary>
    /// Gets whether the parameter is an argument of the constructor of the base type, which can own it.
    /// </summary>
    internal static bool IsPassedToBase(IParameterSymbol parameter, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        foreach (var reference in parameter.ContainingType.DeclaringSyntaxReferences)
        {
            if (reference.GetSyntax(cancellationToken) is TypeDeclarationSyntax { BaseList: { } baseList })
            {
                using var walker = UsagesWalker.Borrow(parameter, baseList, semanticModel, cancellationToken);
                if (walker.Usages.Any(x => !IsInNameof(x) && !IsReceiver(x)))
                {
                    return true;
                }
            }
        }

        return false;
    }

    // The initializers of fields and properties and the arguments of the base type run in the constructor, the other members later.
    private static bool IsCapture(IdentifierNameSyntax usage)
    {
        return usage.FirstAncestor<MemberDeclarationSyntax>() switch
        {
            TypeDeclarationSyntax or BaseFieldDeclarationSyntax => false,
            PropertyDeclarationSyntax { Initializer: { } initializer } => !initializer.Contains(usage),
            _ => true,
        };
    }

    private static bool IsStoredElsewhere(IdentifierNameSyntax usage, INamedTypeSymbol containingType, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        using var values = RecursiveValues.Borrow(new ExpressionSyntax[] { usage }, semanticModel, cancellationToken);
        return Disposable.Assigns(usage, semanticModel, cancellationToken, out _) ||
               Disposable.StoresAny(values, containingType, semanticModel, cancellationToken);
    }

    // a.Member and a?.Member only read the value.
    private static bool IsReceiver(IdentifierNameSyntax usage)
    {
        return usage.Parent switch
        {
            MemberAccessExpressionSyntax { Expression: { } expression } => expression == usage,
            ConditionalAccessExpressionSyntax { Expression: { } expression } => expression == usage,
            _ => false,
        };
    }

    private static bool IsInNameof(IdentifierNameSyntax usage)
    {
        return usage.Ancestors().OfType<InvocationExpressionSyntax>().Any(x => x.IsNameOf());
    }
}
