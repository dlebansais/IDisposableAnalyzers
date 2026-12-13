namespace IDisposableAnalyzers;

using System;
using System.Diagnostics.CodeAnalysis;
using System.Threading;

using Gu.Roslyn.AnalyzerExtensions;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

internal static partial class Disposable
{
    internal static bool Stores(LocalOrParameter localOrParameter, SemanticModel semanticModel, CancellationToken cancellationToken, [NotNullWhen(true)] out ISymbol? container)
    {
        using var recursion = Recursion.Borrow(localOrParameter.Symbol.ContainingType, semanticModel, cancellationToken);
        using var walker = UsagesWalker.Borrow(localOrParameter, semanticModel, cancellationToken);
        foreach (var usage in walker.Usages)
        {
            if (Stores(usage, recursion, out container))
            {
                return true;
            }
        }

        container = null;
        return false;
    }

    internal static bool StoresAny(RecursiveValues recursive, INamedTypeSymbol containingType, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        using var recursion = Recursion.Borrow(containingType, semanticModel, cancellationToken);
        recursive.Reset();
        while (recursive.MoveNext())
        {
            if (Stores(recursive.Current, recursion, out _))
            {
                return true;
            }
        }

        return false;
    }

    private static bool Stores(ExpressionSyntax candidate, Recursion recursion, [NotNullWhen(true)] out ISymbol? container)
    {
        switch (candidate)
        {
            case { Parent: MemberAccessExpressionSyntax { Parent: InvocationExpressionSyntax { ArgumentList.Arguments: { Count: 1 } arguments } invocation } }
                when invocation.IsSymbol(KnownSymbols.DisposableMixins.DisposeWith, recursion.SemanticModel, recursion.CancellationToken) &&
                     recursion.SemanticModel.TryGetSymbol(arguments[0].Expression, recursion.CancellationToken, out container):
                return true;
            case { Parent: InitializerExpressionSyntax { Parent: ImplicitArrayCreationExpressionSyntax arrayCreation } }:
                return StoresOrAssigns(arrayCreation, out container);
            case { Parent: InitializerExpressionSyntax { Parent: ArrayCreationExpressionSyntax arrayCreation } }:
                return StoresOrAssigns(arrayCreation, out container);
            case { Parent: InitializerExpressionSyntax { Parent: BaseObjectCreationExpressionSyntax objectInitializer } }:
                return StoresOrAssigns(objectInitializer, out container);
            case { Parent: ExpressionElementSyntax { Parent: CollectionExpressionSyntax collectionExpression } }:
                return StoresOrAssigns(collectionExpression, out container);
            case { Parent: AssignmentExpressionSyntax { Right: { } right, Left: ElementAccessExpressionSyntax { Expression: { } element } } }
                when right.Contains(candidate):
                return recursion.SemanticModel.TryGetSymbol(element, recursion.CancellationToken, out container);
            case { }
                when Identity(candidate, recursion) is { } id &&
                     Stores(id, recursion, out container):
                return true;
            case { Parent: ArgumentSyntax { Parent: ArgumentListSyntax { Parent: BaseObjectCreationExpressionSyntax _ } } argument }
                when recursion.Target(argument) is { } target:
                if (DisposedByReturnValue(target, recursion, out var objectCreation) ||
                    AccessibleInReturnValue(target, recursion, out objectCreation))
                {
                    return StoresOrAssigns(objectCreation, out container);
                }

                container = null;
                return false;
            case { Parent: ArgumentSyntax { Parent: TupleExpressionSyntax tupleExpression } }:
                return StoresOrAssigns(tupleExpression, out container);
            case { Parent: ArgumentSyntax { Parent: ArgumentListSyntax { Parent: InvocationExpressionSyntax invocation } } argument }
                when recursion.Target(argument) is { Symbol: { } parameter } target:
                if (target.Declaration is null &&
                    invocation.Expression is MemberAccessExpressionSyntax memberAccess)
                {
                    if (parameter.ContainingType.AllInterfaces.TryFirst(x => x == KnownSymbols.IEnumerable, out _))
                    {
                        switch (parameter.ContainingSymbol.Name)
                        {
                            case "Add":
                            case "AddAfter":
                            case "AddBefore":
                            case "AddFirst":
                            case "AddLast":
                            case "AddOrUpdate":
                            case "Insert":
                            case "Push":
                            case "Enqueue":
                            case "GetOrAdd":
                            case "TryAdd":
                            case "TryUpdate":

                            // Only the elements are stored, not the collection that holds them.
                            case "AddRange"
                                when recursion.SemanticModel.GetTypeInfoSafe(candidate, recursion.CancellationToken).Type is not { } type ||
                                     !IsAssignableFrom(type, recursion.SemanticModel.Compilation):
                                return recursion.SemanticModel.TryGetSymbol(memberAccess.Expression, recursion.CancellationToken, out container);
                        }
                    }
                    else
                    {
                        switch (parameter.ContainingSymbol)
                        {
                            // Exchanging into a field or property assigns it, see Assigns.
                            case { ContainingType.MetadataName: "Interlocked", MetadataName: "Exchange" }
                                when InterlockedExchangeLocation(candidate, recursion) is not { } location ||
                                     !AssignsMember(location, recursion, out _):
                            case { ContainingType.MetadataName: "ServiceCollection" }:
                            case { ContainingType.MetadataName: "IServiceCollection" }:
                            case { ContainingType.MetadataName: "ServiceCollectionServiceExtensions" }:

                            // The code that reads the channel, the task or the queue gets the value and disposes it.
                            case { ContainingType.MetadataName: "ChannelWriter`1", MetadataName: "WriteAsync" or "TryWrite" }:
                            case { ContainingType.MetadataName: "TaskCompletionSource`1", MetadataName: "SetResult" or "TrySetResult" }:
                            case { ContainingType.MetadataName: "PriorityQueue`2", MetadataName: "Enqueue" }:
                            case { MetadataName: "RegisterForDispose" }:
                            case { MetadataName: "RegisterForDisposeAsync" }:
                                return recursion.SemanticModel.TryGetSymbol(memberAccess.Expression, recursion.CancellationToken, out container);
                        }
                    }
                }

                if (Stores(target, recursion, out container))
                {
                    return true;
                }

                if (DisposedByReturnValue(target, recursion, out var creation) ||
                    AccessibleInReturnValue(target, recursion, out creation))
                {
                    return StoresOrAssigns(creation, out container);
                }

                container = null;
                return false;

            case { Parent: EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax variableDeclarator } }
                when recursion.Target(variableDeclarator) is { } target:
                return Stores(target, recursion, out container);
            case { }
                when recursion.Operand(candidate) is { } operand:
                return Stores(operand, recursion, out container);
            case InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "DisposeWith" }, ArgumentList.Arguments: { Count: 1 } arguments } invocation
                when !WrapsReceiver(invocation, recursion.SemanticModel, recursion.CancellationToken):
                container = recursion.SemanticModel.GetSymbolSafe(arguments[0].Expression, recursion.CancellationToken);
                return container != null;
            case InvocationExpressionSyntax { ArgumentList.Arguments: { Count: 2 } arguments } invocation
                when invocation.TryGetMethodName(out var name) &&
                     name == "DisposeWith" &&
                     recursion.SemanticModel.TryGetSymbol(invocation, recursion.CancellationToken, out var method) &&
                     method is { IsStatic: true, IsExtensionMethod: true } &&
                     !WrapsReceiver(method):
                container = recursion.SemanticModel.GetSymbolSafe(arguments[1].Expression, recursion.CancellationToken);
                return container != null;
            default:
                container = null;
                return false;
        }

        bool StoresOrAssigns(ExpressionSyntax expression, out ISymbol? result)
        {
            if (Stores(expression, recursion, out result))
            {
                return true;
            }

            if (Assigns(expression, recursion, out var fieldOrProperty))
            {
                result = fieldOrProperty.Symbol;
                return true;
            }

            result = null;
            return false;
        }
    }

    private static bool Stores<TSource, TSymbol, TNode>(Target<TSource, TSymbol, TNode> target, Recursion recursion, [NotNullWhen(true)] out ISymbol? container)
        where TSource : SyntaxNode
        where TSymbol : ISymbol
        where TNode : SyntaxNode
    {
        if (target.Declaration is { })
        {
            using var walker = UsagesWalker.Borrow(target.Symbol, target.Declaration, recursion.SemanticModel, recursion.CancellationToken);
            foreach (var usage in walker.Usages)
            {
                if (Stores(usage, recursion, out container))
                {
                    return true;
                }
            }
        }

        container = null;
        return false;
    }

    // ImmutableArray.Create(x), ImmutableList.CreateRange(xs) and the like return a collection that holds their arguments.
    private static bool IsImmutableCollectionFactory(IMethodSymbol method)
    {
        return method is { IsStatic: true, MetadataName: "Create" or "CreateRange", ContainingType: { IsStatic: true, ContainingNamespace: { MetadataName: "Immutable", ContainingNamespace: { MetadataName: "Collections", ContainingNamespace: { MetadataName: "System", ContainingNamespace.IsGlobalNamespace: true } } } } } &&
               method.ContainingType.MetadataName.StartsWith("Immutable", StringComparison.Ordinal);
    }

    private static bool AccessibleInReturnValue(Target<ArgumentSyntax, IParameterSymbol, SyntaxNode> target, Recursion recursion, [NotNullWhen(true)] out ExpressionSyntax? creation)
    {
        return AccessibleInReturnValue(target, target.Source, recursion, out creation);
    }

    // The location is the outermost call: a private member is not accessible there, even when the method that it calls has access to it.
    private static bool AccessibleInReturnValue(Target<ArgumentSyntax, IParameterSymbol, SyntaxNode> target, SyntaxNode location, Recursion recursion, [NotNullWhen(true)] out ExpressionSyntax? creation)
    {
        switch (target)
        {
            case { Symbol.ContainingSymbol: IMethodSymbol method, Source.Parent: ArgumentListSyntax { Parent: InvocationExpressionSyntax invocation } }:
                creation = invocation;
                if (method.DeclaringSyntaxReferences.IsEmpty)
                {
                    return method == KnownSymbols.Tuple.Create ||
                           method == KnownSymbols.ValueTuple.Create ||
                           method is { MetadataName: "Create", ContainingType.MetadataName: "KeyValuePair" } ||
                           IsImmutableCollectionFactory(method);
                }

                if (method.ReturnsVoid ||
                    invocation.Parent.IsKind(SyntaxKind.ExpressionStatement))
                {
                    return false;
                }

                if (target.Declaration is { })
                {
                    using var walker = UsagesWalker.Borrow(target.Symbol, target.Declaration, recursion.SemanticModel, recursion.CancellationToken);
                    foreach (var usage in walker.Usages)
                    {
                        if (usage.Parent is ArgumentSyntax containingArgument &&
                            recursion.Target(containingArgument) is { } argumentTarget &&
                            AccessibleInReturnValue(argumentTarget, location, recursion, out var containingCreation) &&
                            Returns(containingCreation, recursion))
                        {
                            return true;
                        }
                    }
                }

                return false;

            case { Symbol.ContainingSymbol: { } constructor, Source.Parent: ArgumentListSyntax { Parent: BaseObjectCreationExpressionSyntax objectCreation } }:
                if (constructor.ContainingType.MetadataName.StartsWith("Tuple`", StringComparison.Ordinal) ||
                    constructor.ContainingType.MetadataName == "KeyValuePair`2")
                {
                    creation = objectCreation;
                    return true;
                }

                if (InitializesPositionalProperty(target.Symbol, recursion.CancellationToken, out var positionalProperty) &&
                    recursion.SemanticModel.SemanticModelFor(location)?.IsAccessible(location.SpanStart, positionalProperty.Symbol) == true)
                {
                    creation = objectCreation;
                    return true;
                }

                if (target.Declaration is { })
                {
                    using var walker = UsagesWalker.Borrow(target.Symbol, target.Declaration, recursion.SemanticModel, recursion.CancellationToken);
                    foreach (var usage in walker.Usages)
                    {
                        if (Stores(usage, recursion, out var container) &&
                            FieldOrProperty.TryCreate(container, out var containerMember) &&
                            recursion.SemanticModel.SemanticModelFor(location)?.IsAccessible(location.SpanStart, containerMember.Symbol) == true)
                        {
                            creation = objectCreation;
                            return true;
                        }

                        if (Assigns(usage, recursion, out var fieldOrProperty) &&
                            recursion.SemanticModel.SemanticModelFor(location)?.IsAccessible(location.SpanStart, fieldOrProperty.Symbol) == true)
                        {
                            creation = objectCreation;
                            return true;
                        }
                    }
                }

                creation = default;
                return false;
            default:
                creation = null;
                return false;
        }
    }
}
