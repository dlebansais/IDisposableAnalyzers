namespace IDisposableAnalyzers;

using System.Collections.Generic;
using System.Linq;
using System.Threading;

using Gu.Roslyn.AnalyzerExtensions;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

// Finds what calls do with the values of their ref arguments, by following the ref parameters of the methods declared in source.
// An instance is used for one query: the effects found are kept, so that methods that call each other are visited once.
internal sealed class RefArgumentEffects
{
    private const int MaxDepth = 50;

#pragma warning disable RS1024 // Compare symbols correctly
    private readonly Dictionary<IParameterSymbol, RefArgumentEffect> found = new(ParameterSymbolComparer.Default);
#pragma warning restore RS1024 // Compare symbols correctly
    private int depth;

    // Volatile.Read(ref location) only reads the location.
    internal static bool IsVolatileRead(InvocationExpressionSyntax invocation, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        return invocation.TryGetMethodName(out var name) &&
               name == "Read" &&
               semanticModel.TryGetSymbol(invocation, cancellationToken, out var method) &&
               method.ContainingType == KnownSymbols.Volatile;
    }

    internal RefArgumentEffect Find(InvocationExpressionSyntax invocation, ArgumentSyntax argument, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        if (!argument.RefOrOutKeyword.IsKind(SyntaxKind.RefKeyword) ||
            !semanticModel.TryGetSymbol(invocation, cancellationToken, out var method) ||
            !method.TryFindParameter(argument, out var parameter))
        {
            return RefArgumentEffect.Unknown;
        }

        // A parameter declared in or ref readonly also accepts a ref argument, and cannot be assigned.
        if (parameter.RefKind is not RefKind.Ref ||
            IsVolatileRead(invocation, semanticModel, cancellationToken))
        {
            return RefArgumentEffect.None;
        }

        if (method.ContainingType == KnownSymbols.Interlocked)
        {
            return OfInterlocked(method, invocation, semanticModel, cancellationToken);
        }

        if (method.ContainingType == KnownSymbols.LazyInitializer)
        {
            return RefArgumentEffect.AssignedWhenNull;
        }

        return IsOverridable(method, invocation)
            ? RefArgumentEffect.Unknown
            : OfCall(this.FindInDeclaration(method, parameter.Name, semanticModel, cancellationToken), invocation, semanticModel, cancellationToken);
    }

    // The previous value is lost when the method returns it and the call does not use its result.
    private static RefArgumentEffect OfCall(RefArgumentEffect effect, InvocationExpressionSyntax invocation, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        if (effect.IsPreviousValueReturned &&
            Disposable.IsResultDiscarded(invocation, semanticModel, cancellationToken))
        {
            return new RefArgumentEffect(isAssigned: true, isPreviousValueLost: true, isPreviousValueReturned: false, isReleased: false);
        }

        return effect;
    }

    // Interlocked.Exchange(ref location, value) returns the previous value, which is lost when the result is not used.
    private static RefArgumentEffect OfInterlocked(IMethodSymbol method, InvocationExpressionSyntax invocation, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        var isNull = InterlockedExchange.TryGetArguments(method, invocation, out _, out var value) &&
                     NullValue.Is(value.Expression);
        var isExchange = method.MetadataName == "Exchange";
        var isLost = isExchange &&
                     InterlockedExchange.IsResultDiscarded(invocation, semanticModel, cancellationToken);
        return new RefArgumentEffect(isAssigned: true, isPreviousValueLost: isLost, isPreviousValueReturned: isExchange && !isLost, isReleased: isNull && !isLost);
    }

    // An override can do something else with the parameter.
    private static bool IsOverridable(IMethodSymbol method, InvocationExpressionSyntax invocation)
    {
        return (method.IsVirtual || method.IsAbstract || (method.IsOverride && !method.IsSealed)) &&
               !method.ContainingType.IsSealed &&
               invocation.Expression is not MemberAccessExpressionSyntax { Expression: BaseExpressionSyntax };
    }

    private RefArgumentEffect FindInDeclaration(IMethodSymbol method, string parameterName, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        var definition = (method.ReducedFrom ?? method).OriginalDefinition;
        definition = definition.PartialImplementationPart ?? definition;
        if (definition.Parameters.FirstOrDefault(x => x.Name == parameterName) is not { RefKind: RefKind.Ref } parameter ||
            definition.DeclaringSyntaxReferences.Length != 1 ||
            definition.DeclaringSyntaxReferences[0].GetSyntax(cancellationToken) is not { } declaration ||
            declaration is not (MethodDeclarationSyntax { Body: not null } or MethodDeclarationSyntax { ExpressionBody: not null } or LocalFunctionStatementSyntax { Body: not null } or LocalFunctionStatementSyntax { ExpressionBody: not null }) ||
            semanticModel.SemanticModelFor(declaration) is not { } declarationModel)
        {
            return RefArgumentEffect.Unknown;
        }

        if (this.found.TryGetValue(parameter, out var effect))
        {
            return effect;
        }

        if (this.depth >= MaxDepth)
        {
            return RefArgumentEffect.Unknown;
        }

        // A recursive call adds nothing to what the rest of the method does.
        this.found.Add(parameter, RefArgumentEffect.None);
        this.depth++;
        effect = this.FindInBody(parameter, declaration, declarationModel, cancellationToken);
        this.depth--;
        this.found[parameter] = effect;
        return effect;
    }

    private RefArgumentEffect FindInBody(IParameterSymbol parameter, SyntaxNode declaration, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        var isAssigned = false;
        var isLost = false;
        var isReturned = false;
        var isOnlyAssignedNull = true;
        var isReleased = declaration.DescendantNodes().Any(x => IsDispose(x));
        foreach (var identifier in declaration.DescendantNodes().OfType<IdentifierNameSyntax>())
        {
            if (identifier.Identifier.ValueText != parameter.Name ||
                !SymbolComparer.Equal(semanticModel.GetSymbolSafe(identifier, cancellationToken), parameter))
            {
                continue;
            }

            var (effect, location) = this.OfUsage(identifier, semanticModel, cancellationToken);
            if (!effect.IsAssigned)
            {
                isReleased |= effect.IsReleased;
                continue;
            }

            isAssigned = true;
            isOnlyAssignedNull &= effect.IsReleased;
            isLost |= effect.IsPreviousValueLost &&
                      (location is null || !AssignmentAnalyzer.IsPreviousValueHandled(parameter, identifier, location, semanticModel, cancellationToken, this));
            isReturned |= !isLost &&
                          location is not null &&
                          (effect.IsPreviousValueReturned
                              ? Disposable.IsOnlyReturned(location, parameter.ContainingType, semanticModel, cancellationToken)
                              : effect.IsPreviousValueLost && Disposable.IsPreviousValueOnlyReturned(parameter, location, this, semanticModel, cancellationToken));
        }

        return new RefArgumentEffect(
            isAssigned,
            isPreviousValueLost: isLost,
            isPreviousValueReturned: isReturned && !isLost,
            isReleased: isOnlyAssignedNull && (isReleased || (isAssigned && !isLost)));

        bool IsDispose(SyntaxNode node)
        {
            return node switch
            {
                InvocationExpressionSyntax invocation => DisposeCall.MatchAny(invocation, semanticModel, cancellationToken) is { } dispose &&
                                                         dispose.IsDisposing(parameter, semanticModel, cancellationToken),
                UsingStatementSyntax usingStatement => DisposeCall.IsDisposing(usingStatement, parameter, semanticModel, cancellationToken),
                _ => false,
            };
        }
    }

    // The effect of the expression that uses the parameter, as if the parameter held a value that nothing else owns, and the assignment or the call that has it.
    private (RefArgumentEffect Effect, ExpressionSyntax? Location) OfUsage(ExpressionSyntax usage, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        while (usage.Parent is ParenthesizedExpressionSyntax or PostfixUnaryExpressionSyntax { RawKind: (int)SyntaxKind.SuppressNullableWarningExpression })
        {
            usage = (ExpressionSyntax)usage.Parent;
        }

        switch (usage.Parent)
        {
            case AssignmentExpressionSyntax assignment
                when assignment.Left == usage:
                var keepsValue = assignment.IsKind(SyntaxKind.CoalesceAssignmentExpression) ||
                                 AssignmentAnalyzer.IsLazyCoalesce(assignment, usage, semanticModel, cancellationToken);
                var isNull = assignment.IsKind(SyntaxKind.SimpleAssignmentExpression) &&
                             NullValue.Is(assignment.Right);
                return (new RefArgumentEffect(isAssigned: true, isPreviousValueLost: !keepsValue, isPreviousValueReturned: false, isReleased: isNull), assignment);
            case ArgumentSyntax { Parent: TupleExpressionSyntax tuple }
                when DeconstructionTo(tuple) is { } deconstruction:
                return (RefArgumentEffect.Unknown, deconstruction);
            case ArgumentSyntax argument
                when argument.RefOrOutKeyword.IsEither(SyntaxKind.RefKeyword, SyntaxKind.OutKeyword):
                return argument is { Parent.Parent: InvocationExpressionSyntax call }
                    ? (this.Find(call, argument, semanticModel, cancellationToken), call)
                    : (RefArgumentEffect.Unknown, null);
            case MemberAccessExpressionSyntax { Parent: InvocationExpressionSyntax invocation } memberAccess
                when memberAccess.Expression == usage &&
                     semanticModel.TryGetSymbol(invocation, cancellationToken, out var method) &&
                     OwnershipTransfer.Receiver(method) is { RefKind: RefKind.Ref } receiver:
                return (OfCall(this.FindInDeclaration(method, receiver.Name, semanticModel, cancellationToken), invocation, semanticModel, cancellationToken), invocation);
            case PrefixUnaryExpressionSyntax prefix
                when prefix.Kind() is SyntaxKind.PreIncrementExpression or SyntaxKind.PreDecrementExpression or SyntaxKind.AddressOfExpression:
            case PostfixUnaryExpressionSyntax:
            case RefExpressionSyntax:
                return (RefArgumentEffect.Unknown, null);
            default:
                return (RefArgumentEffect.None, null);
        }

        static AssignmentExpressionSyntax? DeconstructionTo(TupleExpressionSyntax tuple)
        {
            while (tuple.Parent is ArgumentSyntax { Parent: TupleExpressionSyntax outer })
            {
                tuple = outer;
            }

            return tuple.Parent is AssignmentExpressionSyntax assignment && assignment.Left == tuple ? assignment : null;
        }
    }
}
