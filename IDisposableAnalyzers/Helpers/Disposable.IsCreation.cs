namespace IDisposableAnalyzers;

using System;
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Threading;

using Gu.Roslyn.AnalyzerExtensions;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

internal static partial class Disposable
{
    internal static bool IsAlreadyAssignedWithCreated(ExpressionSyntax disposable, SemanticModel semanticModel, CancellationToken cancellationToken, [NotNullWhen(true)] out ISymbol? assignedSymbol)
    {
        if (!IsPotentiallyAssignableFrom(disposable, semanticModel, cancellationToken))
        {
            assignedSymbol = null;
            return false;
        }

        if (disposable is { Parent: AssignmentExpressionSyntax { Parent: ArrowExpressionClauseSyntax { Parent: ConstructorDeclarationSyntax _ } } })
        {
            assignedSymbol = null;
            return false;
        }

        var symbol = semanticModel.GetSymbolSafe(disposable, cancellationToken);
        if (symbol is null)
        {
            assignedSymbol = null;
            return false;
        }

        if (symbol is IPropertySymbol { SetMethod: { } } property &&
            IsAssignableFrom(property.Type, semanticModel.Compilation) &&
            property.TryGetSetter(cancellationToken, out var setter) &&
            (setter.ExpressionBody != null || setter.Body != null))
        {
            // A setter that acquires ownership of the value disposes the previous one itself.
            if (OwnershipTransfer.IsAcquiring(property, semanticModel.Compilation))
            {
                assignedSymbol = null;
                return false;
            }

            using var assignedSymbols = PooledSet<ISymbol>.Borrow();
            using (var pooledAssigned = AssignmentExecutionWalker.Borrow(setter, SearchScope.Recursive, semanticModel, cancellationToken))
            {
                foreach (var assigned in pooledAssigned.Assignments)
                {
                    if (assigned is { Left: { } left, Right: IdentifierNameSyntax { Identifier.ValueText: "value" } } &&
                        IsPotentiallyAssignableFrom(left, semanticModel, cancellationToken) &&
                        semanticModel.GetSymbolSafe(left, cancellationToken) is { } candidate &&
                        candidate.IsEitherKind(SymbolKind.Field, SymbolKind.Property))
                    {
                        _ = assignedSymbols.Add(candidate);
                    }
                }
            }

            foreach (var candidate in assignedSymbols)
            {
                if (IsAssignedWithCreated(candidate, disposable, semanticModel, cancellationToken))
                {
                    assignedSymbol = candidate;
                    return true;
                }
            }

            assignedSymbol = null;
            return false;
        }

        var isAcquiredParameter = IsAcquiredParameter(disposable, semanticModel, cancellationToken);
        if (symbol is IParameterSymbol &&
            !isAcquiredParameter &&
            disposable.TryFirstAncestor<ArrowExpressionClauseSyntax>(out _))
        {
            assignedSymbol = null;
            return false;
        }

        using var assignedValues = AssignedValueWalker.Borrow(disposable, semanticModel, cancellationToken);
        assignedSymbol = assignedValues.CurrentSymbol;
        if (assignedValues.Values.Count == 1 &&
            disposable.Parent is AssignmentExpressionSyntax { Parent: ParenthesizedExpressionSyntax { Parent: BinaryExpressionSyntax { } binary } } &&
            binary.IsKind(SyntaxKind.CoalesceExpression))
        {
            // lazy
            return false;
        }

        if (symbol.IsEither<IParameterSymbol, ILocalSymbol>())
        {
            assignedValues.RemoveAll(x => IsReturnedBefore(x));
        }

        // The value that a parameter receives is like the initializer of a local.
        if (isAcquiredParameter || IsStorageOfThis())
        {
            assignedSymbol = symbol;
            return true;
        }

        using var recursive = RecursiveValues.Borrow(assignedValues.Values, semanticModel, cancellationToken);
        return IsAnyCreation(recursive, semanticModel, cancellationToken) &&
               !(symbol is ILocalSymbol or IParameterSymbol &&
                 assignedValues.Values.All(x => IsHandledByOtherLocal(x, symbol, semanticModel, cancellationToken)));

        // A property that stores the values it acquires may hold one that the instance received before, unless the instance is being constructed.
        bool IsStorageOfThis()
        {
            return symbol is IPropertySymbol storage &&
                   disposable is IdentifierNameSyntax { Parent: not AssignmentExpressionSyntax { Parent: InitializerExpressionSyntax } } or MemberAccessExpressionSyntax { Expression: InstanceExpressionSyntax } &&
                   disposable.FirstAncestor<ConstructorDeclarationSyntax>() is null &&
                   OwnershipTransfer.IsAcquiringStorage(storage, semanticModel.Compilation);
        }

        bool IsReturnedBefore(ExpressionSyntax expression)
        {
            if (expression.TryFirstAncestor(out BlockSyntax? block) &&
                block.Statements.TryFirstOfType<StatementSyntax, ReturnStatementSyntax>(out _))
            {
                if (expression.TryFirstAncestor<ForEachStatementSyntax>(out _) ||
                    expression.TryFirstAncestor<ForStatementSyntax>(out _) ||
                    expression.TryFirstAncestor<WhileStatementSyntax>(out _))
                {
                    return true;
                }

                return !block.Contains(disposable) &&
                       block.SharesAncestor(disposable, out MemberDeclarationSyntax? _);
            }

            return false;
        }
    }

    internal static bool IsAssignedWithCreated(ISymbol symbol, ExpressionSyntax location, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        if (symbol.Kind == SymbolKind.Discard)
        {
            return false;
        }

        if (symbol is IParameterSymbol parameter &&
            OwnershipTransfer.IsTransferred(parameter, location, semanticModel, cancellationToken))
        {
            return true;
        }

        using var walker = AssignedValueWalker.Borrow(symbol, location, semanticModel, cancellationToken);
        using var recursive = RecursiveValues.Borrow(walker.Values, semanticModel, cancellationToken);
        return IsAnyCreation(recursive, semanticModel, cancellationToken);
    }

    // An interface, abstract or extern method declared in source has no body to tell whether it creates the value it returns: its name does, as for a method without source.
    internal static bool IsFactoryWithoutBody(IMethodSymbol method)
    {
        return method is { DeclaringSyntaxReferences.IsEmpty: false, RefKind: RefKind.None } and ({ IsAbstract: true } or { IsExtern: true }) &&
               IsNamedAsCreating(method);
    }

    /// <summary>
    /// Check if any path returns a created IDisposable.
    /// </summary>
    internal static bool IsCreation(ExpressionSyntax candidate, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        if (RecursiveValues.ImplicitUserDefinedConversion(candidate, semanticModel, cancellationToken) is not null)
        {
            using var converted = RecursiveValues.Borrow(new[] { candidate }, semanticModel, cancellationToken);
            return IsAnyCreation(converted, semanticModel, cancellationToken);
        }

        switch (candidate.Kind())
        {
            case SyntaxKind.NullLiteralExpression:
            case SyntaxKind.StringLiteralExpression:
            case SyntaxKind.NumericLiteralExpression:
            case SyntaxKind.TrueLiteralExpression:
            case SyntaxKind.FalseLiteralExpression:
            case SyntaxKind.BaseExpression:
            case SyntaxKind.ThisExpression:
                return false;
        }

        if (!IsPotentiallyAssignableFrom(candidate, semanticModel, cancellationToken))
        {
            return false;
        }

        if (candidate is IdentifierNameSyntax { Identifier.ValueText: "value" } &&
            candidate.FirstAncestor<AccessorDeclarationSyntax>() is { } accessor &&
            accessor.IsKind(SyntaxKind.SetAccessorDeclaration) &&
            !IsAcquiredParameter(candidate, semanticModel, cancellationToken))
        {
            return false;
        }

        if (candidate is BaseObjectCreationExpressionSyntax)
        {
            return true;
        }

        using var recursive = RecursiveValues.Borrow(new[] { candidate }, semanticModel, cancellationToken);
        return IsAnyCreation(recursive, semanticModel, cancellationToken);
    }

    internal static bool IsAnyCreation(RecursiveValues values, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        if (values.IsEmpty)
        {
            return false;
        }

        values.Reset();
        while (values.MoveNext())
        {
            if (IsCreationCore(values.Current, semanticModel, cancellationToken))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsAcquiredParameter(ExpressionSyntax candidate, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        return semanticModel.TryGetSymbol(candidate, cancellationToken, out var symbol) &&
               symbol is IParameterSymbol parameter &&
               OwnershipTransfer.IsTransferred(parameter, candidate, semanticModel, cancellationToken);
    }

    // A collection expression has no natural type: the collection it creates has the type it is converted to.
    private static bool IsCreatedCollection(CollectionExpressionSyntax collectionExpression, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        return semanticModel.GetTypeInfoSafe(collectionExpression, cancellationToken).ConvertedType is { } type &&
               IsAssignableFrom(type, semanticModel.Compilation);
    }

    // A registration on a token that never cancels, or on the token of a local source disposed in the same scope,
    // is released with the source, so it does not have to be disposed.
    private static bool IsRegistrationOnScopedToken(ExpressionSyntax candidate, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        return candidate is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Expression: { } receiver } } &&
               IsScopedToken(receiver);

        bool IsScopedToken(ExpressionSyntax token)
        {
            if (token is DefaultExpressionSyntax)
            {
                return true;
            }

            if (!semanticModel.TryGetSymbol(token, cancellationToken, out var tokenSymbol))
            {
                return false;
            }

            return tokenSymbol switch
            {
                IPropertySymbol { IsStatic: true, MetadataName: "None", ContainingType.MetadataName: "CancellationToken" } => true,
                IPropertySymbol { MetadataName: "Token", ContainingType.MetadataName: "CancellationTokenSource" }
                    => token is MemberAccessExpressionSyntax { Expression: { } source } &&
                       semanticModel.TryGetSymbol(source, cancellationToken, out var sourceSymbol) &&
                       sourceSymbol is ILocalSymbol local &&
                       IsDisposedLocalThatDoesNotEscape(local),
                ILocalSymbol copy
                    => TryGetUnchangedInitializer(copy, out var value) &&
                       IsScopedToken(value),
                _ => false,
            };
        }

        // A local copy of a token, such as `var token = cts.Token;`, is followed to its initializer when nothing assigns it again.
        bool TryGetUnchangedInitializer(ILocalSymbol local, [NotNullWhen(true)] out ExpressionSyntax? value)
        {
            if (local.TrySingleDeclaration(cancellationToken, out var declaration) &&
                declaration is VariableDeclaratorSyntax { Initializer.Value: { } initializer } &&
                declaration.FirstAncestor<BlockSyntax>() is { } scope &&
                !IsAssignedAgain(local, scope))
            {
                value = initializer;
                return true;
            }

            value = null;
            return false;
        }

        bool IsAssignedAgain(ILocalSymbol local, BlockSyntax scope)
        {
            foreach (var node in scope.DescendantNodes())
            {
                var target = node switch
                {
                    AssignmentExpressionSyntax assignment => assignment.Left,
                    ArgumentSyntax { RefKindKeyword.ValueText: "ref" or "out" } argument => argument.Expression,
                    _ => null,
                };

                if (target is IdentifierNameSyntax { Identifier.ValueText: var name } &&
                    name == local.Name &&
                    SymbolEqualityComparer.Default.Equals(semanticModel.GetSymbolSafe(target, cancellationToken), local))
                {
                    return true;
                }
            }

            return false;
        }

        bool IsDisposedLocalThatDoesNotEscape(ILocalSymbol local)
        {
            return Disposes(local, semanticModel, cancellationToken) &&
                   !Returns(new LocalOrParameter(local), semanticModel, cancellationToken) &&
                   !Stores(new LocalOrParameter(local), semanticModel, cancellationToken, out _) &&
                   !Assigns(new LocalOrParameter(local), semanticModel, cancellationToken, out _);
        }
    }

    /// <summary>
    /// Check if any path returns a created IDisposable.
    /// </summary>
    private static bool IsCreationCore(ExpressionSyntax candidate, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        if (candidate.IsMissing)
        {
            return false;
        }

        if (candidate is LiteralExpressionSyntax or DefaultExpressionSyntax or TypeOfExpressionSyntax or InstanceExpressionSyntax or ElementAccessExpressionSyntax)
        {
            return false;
        }

        if (candidate is BaseObjectCreationExpressionSyntax or ArrayCreationExpressionSyntax or ImplicitArrayCreationExpressionSyntax or InitializerExpressionSyntax)
        {
            switch (semanticModel.GetType(candidate, cancellationToken))
            {
                case { } type:
                    return IsAssignableFrom(type, semanticModel.Compilation);
                case null:
                    return false;
            }
        }

        if (candidate is CollectionExpressionSyntax collectionExpression)
        {
            return IsCreatedCollection(collectionExpression, semanticModel, cancellationToken);
        }

        if (semanticModel.TryGetSymbol(candidate, cancellationToken, out var symbol))
        {
            return symbol switch
            {
                // A parameter that acquires ownership is, for the method, like a value it created.
                IParameterSymbol parameter => OwnershipTransfer.IsTransferred(parameter, semanticModel.Compilation),
                ILocalSymbol _ => false,
                IFieldSymbol _ => false,
                IPropertySymbol { ContainingType.MetadataName: "PasswordBox", MetadataName: "SecurePassword" } => true,
                IPropertySymbol _ => false,

                // A method that returns by reference designates a variable that exists already.
                IMethodSymbol { RefKind: not RefKind.None } => false,
                IMethodSymbol { MetadataName: "CreateConnection" } method => InferFromReturnType(method),
                IMethodSymbol { MetadataName: nameof(ToString) } => false,
                IMethodSymbol { MetadataName: nameof(GetHashCode) } => false,
                IMethodSymbol { MetadataName: nameof(Equals) } => false,
                IMethodSymbol { MetadataName: nameof(ReferenceEquals) } => false,
                IMethodSymbol { ContainingType.IsGenericType: true, MetadataName: "GetEnumerator" } => true,
                IMethodSymbol { ContainingType.IsGenericType: false, MetadataName: "GetEnumerator" } => false,
                IMethodSymbol { ContainingType.MetadataName: "Activator", MetadataName: "CreateInstance", IsGenericMethod: false } => InferFromUse(),
                IMethodSymbol { ContainingType.MetadataName: "Activator", MetadataName: "CreateInstance", IsGenericMethod: true } method => InferFromReturnType(method),
                IMethodSymbol { ContainingType.MetadataName: "ActivatorUtilities", MetadataName: "CreateInstance", IsGenericMethod: true } method => InferFromReturnType(method),
                IMethodSymbol { ContainingType.MetadataName: "Control", MetadataName: "FromHandle" } => false,
                IMethodSymbol { ContainingType.MetadataName: "Control", MetadataName: "FromChildHandle" } => false,
                IMethodSymbol { ContainingType.MetadataName: "HwndSource", MetadataName: "FromHwnd" } => false,
                IMethodSymbol { ContainingType.MetadataName: "Process", MetadataName: "Start" } => true,
                IMethodSymbol { MetadataName: "GetService" } => false,
                IMethodSymbol { MetadataName: "GetRequiredService" } => false,
                IMethodSymbol { ContainingType.MetadataName: "CancellationToken", MetadataName: "Register" or "UnsafeRegister" } => !IsRegistrationOnScopedToken(candidate, semanticModel, cancellationToken),
                IMethodSymbol { ContainingType.MetadataName: "ConstructorInfo", MetadataName: "Invoke" } => InferFromUse(),
                IMethodSymbol { ContainingType.MetadataName: "Enumerable" } => false,
                IMethodSymbol { ContainingType.MetadataName: "HttpResponseMessage", MetadataName: "EnsureSuccessStatusCode" } => false,
                IMethodSymbol { ContainingType.MetadataName: "TcpClient", MetadataName: "GetStream" } => false,
                IMethodSymbol { ContainingType.MetadataName: "RelationalDatabaseFacadeExtensions", MetadataName: "GetDbConnection" } => false,
                IMethodSymbol { ContainingType.MetadataName: "DbContextTransactionExtensions", MetadataName: "GetDbTransaction" } => false,
                IMethodSymbol { ContainingType: { MetadataName: "IHttpClientFactory" or "HttpClientFactoryExtensions", ContainingNamespace.Name: "Http" }, MetadataName: "CreateClient" } => false,
                IMethodSymbol { ContainingType: { MetadataName: "JsonElement", ContainingNamespace.Name: "Json" }, MetadataName: "EnumerateArray" or "EnumerateObject" } => false,
                IMethodSymbol { ContainingType.MetadataName: "ResourceManager" } => false,
                IMethodSymbol { ContainingType.MetadataName: "Task" } => false,
                IMethodSymbol { ContainingType.MetadataName: "Task`1" } => false,
                IMethodSymbol { ContainingType.MetadataName: "ValueTask`1" } => false,
                IMethodSymbol { ReturnType.MetadataName: "Task" } => false,
                IMethodSymbol { IsExtensionMethod: true, ReturnType.MetadataName: "ILoggerFactory" } => false,
                IMethodSymbol method => IsMethodCreating(method, semanticModel.Compilation),
                _ => false,
            };

            bool InferFromUse()
            {
                var use = candidate.Parent is PostfixUnaryExpressionSyntax { RawKind: (int)SyntaxKind.SuppressNullableWarningExpression } suppressed
                    ? suppressed.Parent
                    : candidate.Parent;
                if (use is CastExpressionSyntax { Type: { } castType } &&
                    semanticModel.TryGetType(castType, cancellationToken, out var type))
                {
                    if (IsAssignableFrom(type, semanticModel.Compilation))
                    {
                        return true;
                    }

                    if (type.IsSealed)
                    {
                        return false;
                    }
                }

                return false;
            }

            bool InferFromReturnType(IMethodSymbol method)
            {
                if (IsAssignableFrom(method.ReturnType, semanticModel.Compilation))
                {
                    return true;
                }

                if (method.ReturnType.IsSealed)
                {
                    return false;
                }

                return false;
            }
        }

        return false;
    }

    // A method without source creates the element of the tuple it returns when, returning a value of the element type, it would create it.
    private static bool IsMethodCreatingTupleElement(IMethodSymbol method, int count, int position, Compilation compilation)
    {
        if (method.RefKind is not RefKind.None ||
            IsNamedAsCached(method))
        {
            return false;
        }

        if (method.ReturnType is INamedTypeSymbol { IsGenericType: true } returnType &&
            (method.ReturnType == KnownSymbols.TaskOfT || method.ReturnType == KnownSymbols.ValueTaskOfT))
        {
            return returnType.TypeArguments.TrySingle(out var typeArg) &&
                   TupleElementTypeOrNull(typeArg, count, position) is { } awaitedElementType &&
                   !IsTaskFromTypeArgument(method) &&
                   IsAssignableFrom(awaitedElementType, compilation);
        }

        // A method that returns a tuple given as a type argument, such as Enumerable.First on a collection of tuples, returns a tuple that exists already,
        // unless its name says that it creates it, as for a single value.
        return TupleElementTypeOrNull(method.ReturnType, count, position) is { } elementType &&
               (IsNamedAsCreating(method) || !IsTypeArgument(method, method.ReturnType)) &&
               IsMethodCreating(method, elementType, compilation);
    }

    // A method that returns a task given as a type argument, such as Func<Task<Stream>>.Invoke, returns a task that exists already, unless its name says that it creates it.
    private static bool IsTaskFromTypeArgument(IMethodSymbol method)
    {
        return !IsNamedAsCreating(method) &&
               IsTypeArgument(method, method.ReturnType);
    }

    private static bool IsTypeArgument(IMethodSymbol method, ITypeSymbol type)
    {
        return (method.ContainingType is { IsGenericType: true } && AnyMatch(type, method.ContainingType.TypeArguments)) ||
               (method.IsGenericMethod && AnyMatch(type, method.TypeArguments));
    }

    private static ITypeSymbol? TupleElementTypeOrNull(ITypeSymbol type, int count, int position)
    {
        if (type is INamedTypeSymbol tupleType &&
            IsTupleMember(tupleType) &&
            TupleElementCount(tupleType) == count)
        {
            return TupleElementType(tupleType, position);
        }

        return null;
    }

    private static bool IsMethodCreating(IMethodSymbol method, Compilation compilation)
    {
        if (IsNamedAsCached(method))
        {
            return false;
        }

        if (method.ReturnType is INamedTypeSymbol { IsGenericType: true } returnType &&
            (method.ReturnType == KnownSymbols.TaskOfT || method.ReturnType == KnownSymbols.ValueTaskOfT))
        {
            return returnType.TypeArguments.TrySingle(out var typeArg) &&
                   !IsTaskFromTypeArgument(method) &&
                   IsAssignableFrom(typeArg, compilation);
        }

        return IsMethodCreating(method, method.ReturnType, compilation);
    }

    // The rules that decide from its signature whether a method without source creates the value it returns, a value of the created type.
    private static bool IsMethodCreating(IMethodSymbol method, ITypeSymbol createdType, Compilation compilation)
    {
        if (!IsAssignableFrom(createdType, compilation))
        {
            return false;
        }

        if (IsNamedAsCreating(method))
        {
            return true;
        }

        if (method.Name.StartsWith("Find", StringComparison.Ordinal))
        {
            return false;
        }

        if (TypeSymbolComparer.Equal(method.ContainingType, createdType) &&
            !IsNamedAsFactoryOfItsType(method))
        {
            return false;
        }

        if (IsTypeArgument(method, createdType))
        {
            return false;
        }

        if (method.TryGetThisParameter(out var thisParameter) &&
            TypeSymbolComparer.Equal(thisParameter.Type, createdType))
        {
            return false;
        }

        return true;
    }

    private static bool IsNamedAsCreating(IMethodSymbol method)
    {
        return StartsWithWord(method.Name, "Open") ||
               StartsWithWord(method.Name, "Create");
    }

    // A static method of a library such as JsonDocument.Parse or Image.FromFile creates an instance of its own type.
    // The name must tell it: an instance method often returns its own instance, and a method such as Process.GetCurrentProcess may return a shared one.
    private static bool IsNamedAsFactoryOfItsType(IMethodSymbol method)
    {
        return method is { IsStatic: true, DeclaringSyntaxReferences.IsEmpty: true } &&
               (StartsWithWord(method.Name, "Parse") ||
                StartsWithWord(method.Name, "Load") ||
                StartsWithWord(method.Name, "From"));
    }

    // A method such as GetOrCreate, GetOrAdd or GetOrSet returns a value that a cache keeps and gives to other callers, so this caller does not dispose it.
    private static bool IsNamedAsCached(IMethodSymbol method)
    {
        const string prefix = "GetOr";
        return method.Name.Length > prefix.Length &&
               StartsWithWord(method.Name, prefix);
    }

    // True for CreateItem and Create, not for CreatedItem.
    private static bool StartsWithWord(string name, string word)
    {
        return name.StartsWith(word, StringComparison.Ordinal) &&
               (name.Length == word.Length || !char.IsLower(name[word.Length]));
    }

    // The annotation of a return type such as T? does not matter, it is still the type argument.
    private static bool AnyMatch(ITypeSymbol type, ImmutableArray<ITypeSymbol> typeArguments)
    {
        foreach (var typeArgument in typeArguments)
        {
            if (TypeSymbolComparer.Equal(type, typeArgument) ||
                SymbolEqualityComparer.Default.Equals(type, typeArgument))
            {
                return true;
            }
        }

        return false;
    }
}
