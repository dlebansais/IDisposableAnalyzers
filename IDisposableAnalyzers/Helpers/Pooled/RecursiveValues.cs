namespace IDisposableAnalyzers;

using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;

using Gu.Roslyn.AnalyzerExtensions;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

internal sealed class RecursiveValues : IEnumerator<ExpressionSyntax>
{
    private static readonly ConcurrentQueue<RecursiveValues> Cache = new();
    private static readonly ConditionalWeakTable<Compilation, ConcurrentDictionary<SyntaxNode, ExpressionSyntax>> ChainStarts = new();
    private readonly List<ExpressionSyntax> values = new();
    private readonly HashSet<SyntaxNode> checkedLocations = new();

    private int rawIndex = -1;
    private int recursiveIndex = -1;
    private IReadOnlyList<ExpressionSyntax> rawValues = null!;
    private SemanticModel semanticModel = null!;
    private CancellationToken cancellationToken;

    private RecursiveValues()
    {
    }

    object IEnumerator.Current => this.Current;

    public ExpressionSyntax Current => this.values[this.recursiveIndex];

    internal bool IsEmpty => this.rawValues.Count == 0;

    public bool MoveNext()
    {
        if (this.recursiveIndex < this.values.Count - 1)
        {
            this.recursiveIndex++;
            return true;
        }

        if (this.rawIndex < this.rawValues.Count - 1)
        {
            this.rawIndex++;
            if (!this.AddRecursiveValues(this.rawValues[this.rawIndex]))
            {
                return this.MoveNext();
            }

            this.recursiveIndex++;
            return true;
        }

        return false;
    }

    public void Reset()
    {
        this.recursiveIndex = -1;
    }

    public void Dispose()
    {
        this.values.Clear();
        this.checkedLocations.Clear();
        this.rawValues = null!;
        this.rawIndex = -1;
        this.recursiveIndex = -1;
        this.semanticModel = null!;
        this.cancellationToken = CancellationToken.None;
        Cache.Enqueue(this);
    }

    internal static RecursiveValues Borrow(IReadOnlyList<ExpressionSyntax> rawValues, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        var item = Cache.GetOrCreate(() => new RecursiveValues());
        item.rawValues = rawValues;
        item.semanticModel = semanticModel;
        item.cancellationToken = cancellationToken;
        return item;
    }

    // An implicit user-defined conversion has no syntax node of its own: the converted value is what the conversion declaration returns.
    internal static IMethodSymbol? ImplicitUserDefinedConversion(ExpressionSyntax expression, SemanticModel semanticModel, CancellationToken cancellationToken)
        => semanticModel.SemanticModelFor(expression)?.GetConversion(expression, cancellationToken) is { IsUserDefined: true, IsImplicit: true, MethodSymbol: { DeclaringSyntaxReferences.Length: > 0 } method }
            ? method
            : null;

    private bool AddRecursiveValues(ExpressionSyntax assignedValue)
    {
        if (assignedValue.IsMissing ||
            !this.checkedLocations.Add(assignedValue))
        {
            return false;
        }

        if (ImplicitUserDefinedConversion(assignedValue, this.semanticModel, this.cancellationToken) is { } conversion)
        {
            // The operand is converted, not replaced: a disposable it creates is still created, even if the conversion returns something else.
            // An injected or cached operand is only wrapped by the conversion, so it is not one of the values.
            var converted = this.AddOperatorReturnValues(assignedValue, conversion);
            var operand = this.AddCreatedOperandValues(assignedValue);
            return converted || operand;
        }

        return this.AddOperandValues(assignedValue);
    }

    private bool AddCreatedOperandValues(ExpressionSyntax operand)
    {
        var start = this.values.Count;
        _ = this.AddOperandValues(operand);
        for (var i = this.values.Count - 1; i >= start; i--)
        {
            if (this.values[i] is ElementAccessExpressionSyntax ||
                (this.semanticModel.TryGetSymbol(this.values[i], this.cancellationToken, out var symbol) &&
                 symbol is IParameterSymbol or IFieldSymbol or IPropertySymbol))
            {
                this.values.RemoveAt(i);
            }
        }

        return this.values.Count > start;
    }

    private bool AddOperandValues(ExpressionSyntax assignedValue)
    {
        if (assignedValue.Parent is ArgumentSyntax argument &&
            argument.RefOrOutKeyword.IsKind(SyntaxKind.OutKeyword))
        {
            if (assignedValue.TryFirstAncestor(out InvocationExpressionSyntax? invocation) &&
                this.semanticModel.TryGetSymbol(invocation, this.cancellationToken, out var target) &&
                target.TrySingleMethodDeclaration(this.cancellationToken, out var targetDeclaration))
            {
                if (targetDeclaration.TryFindParameter(argument, out var parameter) &&
                    this.semanticModel.TryGetSymbol(parameter, this.cancellationToken, out var parameterSymbol))
                {
                    using var walker = AssignedValueWalker.Borrow(parameterSymbol, this.semanticModel, this.cancellationToken);
                    walker.AddArgumentValues(target, invocation.ArgumentList);
                    return this.AddManyRecursively(walker.Values);
                }

                return false;
            }

            this.values.Add(assignedValue);
            return true;
        }

        if (this.ChainStart(assignedValue) is { } start)
        {
            if (start.IsMissing ||
                !this.checkedLocations.Add(start))
            {
                return false;
            }

            assignedValue = start;
        }

        switch (assignedValue)
        {
            case ArrayCreationExpressionSyntax _:
            case CollectionExpressionSyntax _:
            case DefaultExpressionSyntax _:
            case ElementAccessExpressionSyntax _:
            case ImplicitArrayCreationExpressionSyntax _:
            case InitializerExpressionSyntax _:
            case LiteralExpressionSyntax _:
            case BaseObjectCreationExpressionSyntax _:
            case TypeOfExpressionSyntax _:
                this.values.Add(assignedValue);
                return true;
            case BinaryExpressionSyntax or CastExpressionSyntax
                when this.UserDefinedOperator(assignedValue) is { } method:
                return this.AddOperatorReturnValues(assignedValue, method);
            case BinaryExpressionSyntax { Left: { }, OperatorToken.ValueText: "as" } binary:
                return this.AddRecursiveValues(binary.Left);
            case BinaryExpressionSyntax { Left: { }, OperatorToken.ValueText: "??", Right: { } } binary:
                var left = this.AddRecursiveValues(binary.Left);
                var right = this.AddRecursiveValues(binary.Right);
                return left || right;
            case CastExpressionSyntax cast:
                return this.AddRecursiveValues(cast.Expression);
            case ParenthesizedExpressionSyntax { Expression: { } inner }:
                return this.AddRecursiveValues(inner);
            case PostfixUnaryExpressionSyntax { RawKind: (int)SyntaxKind.SuppressNullableWarningExpression, Operand: { } operand }:
                return this.AddRecursiveValues(operand);
            case ConditionalExpressionSyntax { WhenTrue: { }, WhenFalse: { } } conditional:
                var whenTrue = this.AddRecursiveValues(conditional.WhenTrue);
                var whenFalse = this.AddRecursiveValues(conditional.WhenFalse);
                return whenTrue || whenFalse;
            case SwitchExpressionSyntax { Arms: { } arms }:
                var added = false;
                foreach (var arm in arms)
                {
                    added |= this.AddRecursiveValues(arm.Expression);
                }

                return added;
            case AwaitExpressionSyntax awaitExpression:
                using (var walker = ReturnValueWalker.Borrow(awaitExpression, ReturnValueSearch.RecursiveInside, this.semanticModel, this.cancellationToken))
                {
                    return this.AddManyRecursively(walker.Values);
                }

            case ConditionalAccessExpressionSyntax { WhenNotNull: { } whenNotNull }:
                return this.AddRecursiveValues(whenNotNull);
        }

        if (this.semanticModel.TryGetSymbol(assignedValue, this.cancellationToken, out var symbol))
        {
            switch (symbol)
            {
                case ILocalSymbol _:
                    using (var walker = AssignedValueWalker.Borrow(assignedValue, this.semanticModel, this.cancellationToken))
                    {
                        return this.AddManyRecursively(walker.Values);
                    }

                case IParameterSymbol _:
                    this.values.Add(assignedValue);
                    using (var walker = AssignedValueWalker.Borrow(assignedValue, this.semanticModel, this.cancellationToken))
                    {
                        return this.AddManyRecursively(walker.Values);
                    }

                case IFieldSymbol _:
                    this.values.Add(assignedValue);
                    return true;
                case IPropertySymbol property
                    when property is { ContainingType.MetadataName: "Task`1", MetadataName: "Result" } &&
                     assignedValue is MemberAccessExpressionSyntax { Expression: { } expression }:
                    return this.AddRecursiveValues(expression);
                case IMethodSymbol method
                    when method is { ContainingType.MetadataName: "TaskAwaiter`1", MetadataName: "GetResult" } &&
                         assignedValue is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Expression: InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Expression: { } expression, Name: IdentifierNameSyntax { Identifier.ValueText: "GetAwaiter" } } } } }:
                    return this.AddRecursiveValues(expression);
                case IMethodSymbol _
                    when Await.AsTask(assignedValue, this.semanticModel, this.cancellationToken) is { } valueTask:
                    return this.AddRecursiveValues(valueTask);
                case IMethodSymbol method
                    when method is { ContainingType.MetadataName: "Interlocked", MetadataName: "Exchange" } &&
                         assignedValue is InvocationExpressionSyntax invocation &&
                         InterlockedExchange.TryGetArguments(method, invocation, out var location, out var value):
                    using (var walker = AssignedValueWalker.Borrow(location.Expression, this.semanticModel, this.cancellationToken))
                    {
                        return this.AddManyRecursively(walker.Values) &&
                               this.AddRecursiveValues(value.Expression);
                    }

                case IMethodSymbol { DeclaringSyntaxReferences.Length: 0 }:
                case IPropertySymbol { DeclaringSyntaxReferences.Length: 0 }:
                    this.values.Add(assignedValue);
                    return true;
                case IMethodSymbol method
                    when Disposable.IsFactoryWithoutBody(method):
                    this.values.Add(assignedValue);
                    return true;
                case IPropertySymbol _:
                case IMethodSymbol _:
                    using (var walker = ReturnValueWalker.Borrow(assignedValue, ReturnValueSearch.RecursiveInside, this.semanticModel, this.cancellationToken))
                    {
                        return this.AddManyRecursively(walker.Values);
                    }
            }
        }

        return false;
    }

    // The value that a chain of calls returns, when each call returns its receiver: new Builder() in new Builder().Add(x).Add(y).
    // Generated code can chain thousands of calls, so the chain is followed in a loop: a recursion overflows the stack.
    // An analyzer looks up the value of each link, so the result is kept for all the links: the whole chain is not followed again for each one.
    private ExpressionSyntax? ChainStart(ExpressionSyntax expression)
    {
        if (expression is not InvocationExpressionSyntax)
        {
            return null;
        }

        var cache = ChainStarts.GetValue(this.semanticModel.Compilation, _ => new ConcurrentDictionary<SyntaxNode, ExpressionSyntax>());
        if (cache.TryGetValue(expression, out var start))
        {
            return start;
        }

        var links = new List<ExpressionSyntax>();
        var current = expression;
        while (start is null &&
               this.ReturnedReceiver(current) is { } receiver)
        {
            links.Add(current);
            current = receiver;
            _ = cache.TryGetValue(current, out start);
        }

        if (links.Count == 0)
        {
            return null;
        }

        start ??= current;
        foreach (var link in links)
        {
            _ = cache.TryAdd(link, start);
        }

        return start;
    }

    // The receiver when the call returns it, such as builder.Add(x) in builder.Add(x).Add(y).
    private ExpressionSyntax? ReturnedReceiver(ExpressionSyntax expression)
    {
        return expression is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Expression: { } receiver } } invocation &&
               !receiver.IsKind(SyntaxKind.IdentifierName) &&
               !receiver.IsKind(SyntaxKind.SimpleMemberAccessExpression) &&
               this.semanticModel.TryGetSymbol(invocation, this.cancellationToken, out var method) &&
               ReturnsReceiver(method)
                   ? receiver
                   : null;

        bool ReturnsReceiver(IMethodSymbol candidate)
        {
            return candidate.DeclaringSyntaxReferences.Length == 0
                ? Disposable.AssumeIsIdentity(candidate)
                : !Disposable.IsFactoryWithoutBody(candidate) &&
                  Disposable.ReturnsReceiver(invocation, this.semanticModel, this.cancellationToken);
        }
    }

    // A user-defined operator or conversion returns what its declaration returns, such as a wrapper it creates, not its operand.
    private IMethodSymbol? UserDefinedOperator(ExpressionSyntax expression)
        => this.semanticModel.GetSymbolSafe(expression, this.cancellationToken) is IMethodSymbol { MethodKind: MethodKind.UserDefinedOperator or MethodKind.Conversion } method
            ? method
            : null;

    private bool AddOperatorReturnValues(ExpressionSyntax expression, IMethodSymbol method)
    {
        if (method.TrySingleDeclaration(this.cancellationToken, out SyntaxNode? declaration))
        {
            using var walker = Gu.Roslyn.AnalyzerExtensions.ReturnValueWalker.Borrow(declaration);
            return this.AddManyRecursively(walker.ReturnValues);
        }

        this.values.Add(expression);
        return true;
    }

    private bool AddManyRecursively(IReadOnlyList<ExpressionSyntax> newValues)
    {
        var addedAny = false;
        foreach (var value in newValues)
        {
            addedAny |= this.AddRecursiveValues(value);
        }

        return addedAny;
    }
}
