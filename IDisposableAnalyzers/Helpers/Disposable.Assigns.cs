namespace IDisposableAnalyzers;

using System.Threading;
using Gu.Roslyn.AnalyzerExtensions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

internal static partial class Disposable
{
    internal static bool Assigns(LocalOrParameter localOrParameter, SemanticModel semanticModel, CancellationToken cancellationToken, out FieldOrProperty first)
    {
        if (localOrParameter.TryGetScope(cancellationToken, out var scope) &&
            localOrParameter is { ContainingSymbol.ContainingType: { } containingType })
        {
            using var recursion = Recursion.Borrow(containingType, semanticModel, cancellationToken);
            return Assigns(new Target<SyntaxNode, ISymbol, SyntaxNode>(null!, localOrParameter.Symbol, scope), recursion, out first);
        }

        first = default;
        return false;
    }

    internal static bool Assigns(ExpressionSyntax candidate, SemanticModel semanticModel, CancellationToken cancellationToken, out FieldOrProperty first)
    {
        if (candidate.TryFirstAncestor(out TypeDeclarationSyntax? containingTypeDeclaration) &&
            semanticModel.TryGetNamedType(containingTypeDeclaration, cancellationToken, out var containingType))
        {
            using var recursion = Recursion.Borrow(containingType, semanticModel, cancellationToken);
            return Assigns(candidate, recursion, out first);
        }

        first = default;
        return false;
    }

    private static bool Assigns<TSource, TSymbol, TNode>(Target<TSource, TSymbol, TNode> target, Recursion recursion, out FieldOrProperty fieldOrProperty)
          where TSource : SyntaxNode
          where TSymbol : class, ISymbol
          where TNode : SyntaxNode
    {
        if (target.Declaration is { })
        {
            using var walker = UsagesWalker.Borrow(target.Symbol, target.Declaration, recursion.SemanticModel, recursion.CancellationToken);
            foreach (var usage in walker.Usages)
            {
                if (Assigns(usage, recursion, out fieldOrProperty))
                {
                    return true;
                }
            }
        }

        fieldOrProperty = default;
        return false;
    }

    private static bool Assigns(ExpressionSyntax candidate, Recursion recursion, out FieldOrProperty fieldOrProperty)
    {
        fieldOrProperty = default;
        return candidate switch
        {
            { }
            when Identity(candidate, recursion) is { } id &&
                 Assigns(id, recursion, out fieldOrProperty)
            => true,
            { }
            when CollectionCopy(candidate, recursion) is { } copy &&
                 Assigns(copy, recursion, out fieldOrProperty)
            => true,
            { }
            when recursion.Operand(candidate) is { } operand
            => Assigns(operand, recursion, out fieldOrProperty) &&
               recursion.ContainingType.IsAssignableTo(fieldOrProperty.Symbol.ContainingType, recursion.SemanticModel.Compilation),
            { Parent: AssignmentExpressionSyntax { RawKind: (int)SyntaxKind.SimpleAssignmentExpression or (int)SyntaxKind.CoalesceAssignmentExpression, Left: { } left, Right: { } right } }
            => right.Contains(candidate) &&
               recursion.SemanticModel.TryGetSymbol(left, recursion.CancellationToken, out var assignedSymbol) &&
               FieldOrProperty.TryCreate(assignedSymbol, out fieldOrProperty),
            { }
            when InterlockedExchangeLocation(candidate, recursion) is { } location
            => AssignsMember(location, recursion, out fieldOrProperty),
            { Parent: ArgumentSyntax { Parent: ArgumentListSyntax { Parent: InvocationExpressionSyntax _ } } argument }
            => recursion.Target(argument) is { } target &&
               Assigns(target, recursion, out fieldOrProperty) &&
               recursion.ContainingType.IsAssignableTo(fieldOrProperty.Symbol.ContainingType, recursion.SemanticModel.Compilation),
            { Parent: MemberAccessExpressionSyntax { Parent: InvocationExpressionSyntax invocation } }
                when DisposedByReturnValue(invocation, recursion, out _)
                => Assigns(invocation, recursion, out fieldOrProperty),
            { Parent: EqualsValueClauseSyntax _ }
                when InitializesMember(candidate, recursion, out fieldOrProperty)
                => true,
            { Parent: EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax variableDeclarator } }
            => recursion.Target(variableDeclarator) is { } target &&
               Assigns(target, recursion, out fieldOrProperty),
            _ => false,
        };
    }

    // The location of Interlocked.Exchange(ref location, candidate) or Interlocked.CompareExchange(ref location, candidate, comparand), to which candidate is assigned.
    private static ExpressionSyntax? InterlockedExchangeLocation(ExpressionSyntax candidate, Recursion recursion)
    {
        return candidate is { Parent: ArgumentSyntax { Parent: ArgumentListSyntax { Parent: InvocationExpressionSyntax invocation, Arguments: { Count: >= 2 } arguments } } argument } &&
               arguments[1] == argument &&
               arguments[0] is { RefKindKeyword.ValueText: "ref", Expression: { } location } &&
               recursion.SemanticModel.TryGetSymbol(invocation, recursion.CancellationToken, out var method) &&
               method is { MetadataName: "Exchange" or "CompareExchange" } &&
               method.ContainingType == KnownSymbols.Interlocked
                   ? location
                   : null;
    }

    private static bool AssignsMember(ExpressionSyntax location, Recursion recursion, out FieldOrProperty fieldOrProperty)
    {
        fieldOrProperty = default;
        return recursion.SemanticModel.TryGetSymbol(location, recursion.CancellationToken, out var assignedSymbol) &&
               FieldOrProperty.TryCreate(assignedSymbol, out fieldOrProperty);
    }

    // items.ToArray(), items.ToList(), [.. items] and the like copy the elements of a collection, so the copy holds what the collection holds.
    private static ExpressionSyntax? CollectionCopy(ExpressionSyntax candidate, Recursion recursion)
    {
        if (candidate is { Parent: SpreadElementSyntax { Parent: CollectionExpressionSyntax collectionExpression } } &&
            recursion.SemanticModel.TryGetType(candidate, recursion.CancellationToken, out var spreadType) &&
            !IsAssignableFrom(spreadType, recursion.SemanticModel.Compilation))
        {
            return collectionExpression;
        }

        if (candidate is { Parent: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "ToArray" or "ToList" or "ToHashSet" or "ToImmutableArray" or "ToImmutableList" or "ToImmutableHashSet", Parent: InvocationExpressionSyntax invocation } memberAccess } &&
            memberAccess.Expression == candidate &&
            recursion.SemanticModel.TryGetSymbol(invocation, recursion.CancellationToken, out var method) &&
            method.DeclaringSyntaxReferences.IsEmpty &&
            recursion.SemanticModel.TryGetType(candidate, recursion.CancellationToken, out var type) &&
            !IsAssignableFrom(type, recursion.SemanticModel.Compilation))
        {
            return invocation;
        }

        return null;
    }

    private static bool InitializesMember(ExpressionSyntax candidate, Recursion recursion, out FieldOrProperty fieldOrProperty)
    {
        switch (candidate)
        {
            case { Parent: EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax { Parent.Parent: FieldDeclarationSyntax } variableDeclarator } }
                when recursion.SemanticModel.TryGetSymbol(variableDeclarator, recursion.CancellationToken, out ISymbol? field):
                return FieldOrProperty.TryCreate(field, out fieldOrProperty);
            case { Parent: EqualsValueClauseSyntax { Parent: PropertyDeclarationSyntax propertyDeclaration } }
                when recursion.SemanticModel.TryGetSymbol(propertyDeclaration, recursion.CancellationToken, out var property):
                return FieldOrProperty.TryCreate(property, out fieldOrProperty);
            default:
                fieldOrProperty = default;
                return false;
        }
    }

    // The parameter of a positional record initializes the property that the compiler declares for it.
    private static bool InitializesPositionalProperty(IParameterSymbol parameter, CancellationToken cancellationToken, out FieldOrProperty fieldOrProperty)
    {
        if (parameter is { ContainingSymbol: IMethodSymbol { MethodKind: MethodKind.Constructor }, ContainingType.IsRecord: true } &&
            parameter.TrySingleDeclaration(cancellationToken, out var parameterDeclaration))
        {
            foreach (var member in parameter.ContainingType.GetMembers(parameter.Name))
            {
                if (member is IPropertySymbol property &&
                    property.DeclaringSyntaxReferences.TrySingle(out var reference) &&
                    reference.GetSyntax(cancellationToken) == parameterDeclaration)
                {
                    return FieldOrProperty.TryCreate(property, out fieldOrProperty);
                }
            }
        }

        fieldOrProperty = default;
        return false;
    }
}
