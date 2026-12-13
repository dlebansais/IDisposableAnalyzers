namespace IDisposableAnalyzers;

using System.Threading;

using Gu.Roslyn.AnalyzerExtensions;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

internal readonly struct DisposeCall
{
    internal readonly InvocationExpressionSyntax Invocation;

    internal DisposeCall(InvocationExpressionSyntax invocation)
    {
        this.Invocation = invocation;
    }

    internal static DisposeCall? MatchAny(InvocationExpressionSyntax candidate, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        return MatchDispose(candidate, semanticModel, cancellationToken) ??
               MatchDisposeAsync(candidate, semanticModel, cancellationToken);
    }

    internal static DisposeCall? MatchDispose(InvocationExpressionSyntax candidate, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        return candidate.ArgumentList is { Arguments.Count: 0 } &&
               (candidate.IsSymbol(KnownSymbols.IDisposable.Dispose, semanticModel, cancellationToken) ||
                IsRefStructPatternDispose(candidate, semanticModel, cancellationToken) ||
                IsClose(candidate, semanticModel, cancellationToken))
                   ? new DisposeCall(candidate)
                   : (DisposeCall?)null;
    }

    internal static DisposeCall? MatchDisposeAsync(InvocationExpressionSyntax candidate, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        return candidate.ArgumentList is { Arguments.Count: 0 } &&
               candidate.IsSymbol(KnownSymbols.IAsyncDisposable.DisposeAsync, semanticModel, cancellationToken)
                   ? new DisposeCall(candidate)
                   : (DisposeCall?)null;
    }

    // An await using statement replaces exactly `await x.DisposeAsync();` or `await x.DisposeAsync().ConfigureAwait(...);`.
    internal static bool IsAwaitedDisposeAsyncStatement(InvocationExpressionSyntax candidate, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        return MatchDisposeAsync(candidate, semanticModel, cancellationToken) is { } &&
               (FindConfigureAwait(candidate, semanticModel, cancellationToken) ?? candidate).Parent is AwaitExpressionSyntax { Parent: ExpressionStatementSyntax };
    }

    // The ValueTask.ConfigureAwait(...) call made on the result of a DisposeAsync call, if any.
    internal static InvocationExpressionSyntax? FindConfigureAwait(InvocationExpressionSyntax disposeAsync, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        return disposeAsync.Parent is MemberAccessExpressionSyntax { Parent: InvocationExpressionSyntax { ArgumentList.Arguments.Count: 1 } configureAwait } memberAccess &&
               memberAccess.Expression == disposeAsync &&
               configureAwait.IsSymbol(KnownSymbols.ValueTask.ConfigureAwait, semanticModel, cancellationToken)
                   ? configureAwait
                   : null;
    }

    // The statement using (resource) { } disposes the value that the symbol had when the statement started.
    internal static bool IsDisposing(UsingStatementSyntax usingStatement, ISymbol symbol, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        return usingStatement.Expression is { } resource &&
               FindDisposed(resource, semanticModel, cancellationToken) is { } disposed &&
               semanticModel.TryGetSymbol(disposed, cancellationToken, out var disposedSymbol) &&
               IsValueOf(disposedSymbol, symbol, semanticModel, cancellationToken);
    }

    internal ExpressionSyntax? FindDisposed(SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        return this.Invocation switch
        {
            { Expression: MemberAccessExpressionSyntax { Expression: { } expression } }
                => FindDisposed(expression, semanticModel, cancellationToken),
            { Expression: MemberBindingExpressionSyntax _, Parent: ConditionalAccessExpressionSyntax { Expression: { } expression } }
                => FindDisposed(expression, semanticModel, cancellationToken),
            _ => null,
        };
    }

    internal bool IsDisposing(ISymbol symbol, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        if ((this.FindDisposed(semanticModel, cancellationToken) ?? this.FindExchanged(semanticModel, cancellationToken)) is { } disposed &&
            semanticModel.TryGetSymbol(disposed, cancellationToken, out var disposedSymbol))
        {
            return IsValueOf(disposedSymbol, symbol, semanticModel, cancellationToken) ||
                   IsExchangedValueOf(disposedSymbol, symbol, semanticModel, cancellationToken);
        }

        return false;
    }

    // The value put in x by the Interlocked.Exchange(ref x, value) whose previous value of x this call disposes, directly or through a local.
    // After it, x holds that value and not a disposed instance.
    internal ExpressionSyntax? FindExchangedValue(SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        if (this.FindExchange(semanticModel, cancellationToken) is { } exchange)
        {
            return exchange.Value;
        }

        if (this.FindDisposed(semanticModel, cancellationToken) is { } disposed &&
            semanticModel.TryGetSymbol(disposed, cancellationToken, out var disposedSymbol) &&
            (LocalInitializer(disposedSymbol, cancellationToken) ?? PatternMatched(disposedSymbol, cancellationToken)) is { } aliased &&
            Exchange(aliased, semanticModel, cancellationToken) is { } aliasedExchange)
        {
            return aliasedExchange.Value;
        }

        return null;
    }

    // The local, parameter or member whose value is the disposed expression.
    private static ExpressionSyntax? FindDisposed(ExpressionSyntax expression, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        return TryGetName(expression, out var candidate) &&
               TryGetRoot(candidate, out var disposedMember)
                   ? disposedMember
                   : null;

        static bool TryGetName(ExpressionSyntax candidate, out ExpressionSyntax name)
        {
            switch (candidate)
            {
                case ParenthesizedExpressionSyntax { Expression: { } expression }:
                    return TryGetName(expression, out name);
                case CastExpressionSyntax { Expression: { } expression }:
                    return TryGetName(expression, out name);
                case PostfixUnaryExpressionSyntax { Operand: { } expression, OperatorToken.ValueText: "!" }:
                    return TryGetName(expression, out name);
                case BinaryExpressionSyntax { Left: { } expression, OperatorToken.ValueText: "as" }:
                    return TryGetName(expression, out name);
                case IdentifierNameSyntax identifierName:
                    name = identifierName;
                    return true;
                case MemberAccessExpressionSyntax { Expression: { }, Name: IdentifierNameSyntax identifierName }:
                    name = identifierName;
                    return true;
                case MemberBindingExpressionSyntax { Name: IdentifierNameSyntax identifierName }:
                    name = identifierName;
                    return true;
                case FieldExpressionSyntax fieldExpression:
                    name = fieldExpression;
                    return true;
                default:
                    name = null!;
                    return false;
            }
        }

        bool TryGetRoot(ExpressionSyntax expression, out ExpressionSyntax root)
        {
            switch (semanticModel.GetSymbolSafe(expression, cancellationToken))
            {
                case IPropertySymbol { GetMethod: null }:
                    root = null!;
                    return false;
                case IPropertySymbol property
                    when property.IsAbstract || property.IsAutoProperty():
                    root = expression;
                    return true;
                case IPropertySymbol { GetMethod: { DeclaringSyntaxReferences.Length: 1 } getMethod }
                    when getMethod.TrySingleDeclaration(cancellationToken, out SyntaxNode? getterOrExpressionBody):
                    {
                        using var walker = ReturnValueWalker.Borrow(getterOrExpressionBody, ReturnValueSearch.Member, semanticModel, cancellationToken);
                        if (walker.Values.TrySingle(out var returnValue))
                        {
                            switch (returnValue)
                            {
                                case IdentifierNameSyntax name:
                                    root = name;
                                    return true;
                                case MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax _, Name: IdentifierNameSyntax name }:
                                    root = name;
                                    return true;
                                case MemberAccessExpressionSyntax { Expression: MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax _, Name: IdentifierNameSyntax name } }:
                                    root = name;
                                    return true;
                            }
                        }
                    }

                    root = null!;
                    return false;

                default:
                    root = expression;
                    return true;
            }
        }
    }

    // True when the disposed symbol has the value of the symbol: it is the same member, a property that returns it or a pattern variable that matched it.
    private static bool IsValueOf(ISymbol disposedSymbol, ISymbol symbol, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        if (BackingField.MemberOf(disposedSymbol).IsEquivalentTo(BackingField.MemberOf(symbol)))
        {
            return true;
        }

        if (disposedSymbol is IPropertySymbol property &&
            property.TrySingleDeclaration(cancellationToken, out var declaration))
        {
            using var walker = ReturnValueWalker.Borrow(declaration, ReturnValueSearch.Member, semanticModel, cancellationToken);
            return walker.Values.TrySingle(out var returnValue) &&
                   MemberPath.TrySingle(returnValue, out var expression) &&
                   semanticModel.TryGetSymbol(expression, cancellationToken, out ISymbol? nested) &&
                   SymbolComparer.Equal(nested, symbol);
        }

        return PatternMatched(disposedSymbol, cancellationToken) is { } matched &&
               semanticModel.TryGetSymbol(matched, cancellationToken, out var matchedSymbol) &&
               BackingField.MemberOf(matchedSymbol).IsEquivalentTo(BackingField.MemberOf(symbol));
    }

    // var old = Interlocked.Exchange(ref x, value); old?.Dispose(); disposes the previous value of x.
    private static bool IsExchangedValueOf(ISymbol disposedSymbol, ISymbol symbol, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        return (LocalInitializer(disposedSymbol, cancellationToken) ?? PatternMatched(disposedSymbol, cancellationToken)) is { } aliased &&
               ExchangedLocation(aliased, semanticModel, cancellationToken) is { } exchanged &&
               semanticModel.TryGetSymbol(exchanged, cancellationToken, out var exchangedSymbol) &&
               BackingField.MemberOf(exchangedSymbol).IsEquivalentTo(BackingField.MemberOf(symbol));
    }

    // The expression matched by `expression is { } local`, `expression is T local`, `switch (expression) { case T local: }` or `expression switch { T local => ... }`, of which the local is an alias.
    private static ExpressionSyntax? PatternMatched(ISymbol symbol, CancellationToken cancellationToken)
    {
        if (symbol is not ILocalSymbol { DeclaringSyntaxReferences.Length: 1 } local ||
            local.DeclaringSyntaxReferences[0].GetSyntax(cancellationToken) is not SingleVariableDesignationSyntax { Parent: PatternSyntax pattern })
        {
            return null;
        }

        while (pattern.Parent is PatternSyntax parent and (ParenthesizedPatternSyntax or BinaryPatternSyntax { OperatorToken.ValueText: "and" }))
        {
            pattern = parent;
        }

        return pattern.Parent switch
        {
            IsPatternExpressionSyntax { Expression: { } expression } => expression,
            CasePatternSwitchLabelSyntax { Parent: SwitchSectionSyntax { Parent: SwitchStatementSyntax { Expression: { } expression } } } => expression,
            SwitchExpressionArmSyntax { Parent: SwitchExpressionSyntax { GoverningExpression: { } expression } } => expression,
            _ => null,
        };
    }

    private static bool IsRefStructPatternDispose(InvocationExpressionSyntax candidate, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        // A ref struct with an instance Dispose method can be used in a using statement without implementing IDisposable, for example System.Threading.Lock.Scope.
        return candidate.TryGetMethodName(out var name) &&
               name == "Dispose" &&
               semanticModel.TryGetSymbol(candidate, cancellationToken, out var method) &&
               method is { IsStatic: false, IsExtensionMethod: false, ReturnsVoid: true, Parameters.Length: 0, ContainingType.IsRefLikeType: true };
    }

    // The Close method of these types does the same as Dispose. This is not true of all types: a DbConnection can be opened again.
    private static bool IsClose(InvocationExpressionSyntax candidate, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        if (candidate.TryGetMethodName(out var name) &&
            name == "Close" &&
            semanticModel.TryGetSymbol(candidate, cancellationToken, out var method) &&
            method is { IsStatic: false, Parameters.Length: 0 })
        {
            while (method.OverriddenMethod is { } overridden)
            {
                method = overridden;
            }

            return method.ContainingType == KnownSymbols.Stream ||
                   method.ContainingType == KnownSymbols.TextReader ||
                   method.ContainingType == KnownSymbols.TextWriter ||
                   method.ContainingType == KnownSymbols.BinaryReader ||
                   method.ContainingType == KnownSymbols.BinaryWriter;
        }

        return false;
    }

    // The location x of Interlocked.Exchange(ref x, value), seen through parentheses, casts, as and the null-forgiving operator.
    private static ExpressionSyntax? ExchangedLocation(ExpressionSyntax candidate, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        return Exchange(candidate, semanticModel, cancellationToken)?.Location;
    }

    // The location x and the value of the invocation Interlocked.Exchange(ref x, value), seen through parentheses, casts, as and the null-forgiving operator.
    private static (ExpressionSyntax Location, ExpressionSyntax Value)? Exchange(ExpressionSyntax candidate, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        return candidate switch
        {
            ParenthesizedExpressionSyntax { Expression: { } expression } => Exchange(expression, semanticModel, cancellationToken),
            CastExpressionSyntax { Expression: { } expression } => Exchange(expression, semanticModel, cancellationToken),
            PostfixUnaryExpressionSyntax { Operand: { } expression, OperatorToken.ValueText: "!" } => Exchange(expression, semanticModel, cancellationToken),
            BinaryExpressionSyntax { Left: { } expression, OperatorToken.ValueText: "as" } => Exchange(expression, semanticModel, cancellationToken),
            InvocationExpressionSyntax { ArgumentList.Arguments.Count: 2 } exchange
                when semanticModel.TryGetSymbol(exchange, cancellationToken, out var method) &&
                     method is { MetadataName: "Exchange" } &&
                     InterlockedExchange.TryGetArguments(method, exchange, out var location, out var value)
                => (location.Expression, value.Expression),
            _ => null,
        };
    }

    // The initializer of `var local = expression;`.
    private static ExpressionSyntax? LocalInitializer(ISymbol symbol, CancellationToken cancellationToken)
    {
        return symbol is ILocalSymbol { DeclaringSyntaxReferences.Length: 1 } local &&
               local.DeclaringSyntaxReferences[0].GetSyntax(cancellationToken) is VariableDeclaratorSyntax { Initializer.Value: { } value }
                   ? value
                   : null;
    }

    // Interlocked.Exchange(ref x, value)?.Dispose() disposes the previous value of x.
    private ExpressionSyntax? FindExchanged(SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        return this.FindExchange(semanticModel, cancellationToken)?.Location;
    }

    // The location x and the value of the Interlocked.Exchange(ref x, value) whose result is the receiver of this call.
    private (ExpressionSyntax Location, ExpressionSyntax Value)? FindExchange(SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        return this.Invocation switch
        {
            { Expression: MemberAccessExpressionSyntax { Expression: { } expression } } => Exchange(expression, semanticModel, cancellationToken),
            { Expression: MemberBindingExpressionSyntax _, Parent: ConditionalAccessExpressionSyntax { Expression: { } expression } } => Exchange(expression, semanticModel, cancellationToken),
            _ => null,
        };
    }
}
