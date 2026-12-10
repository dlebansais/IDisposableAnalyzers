namespace IDisposableAnalyzers;

using System.Threading;

using Gu.Roslyn.AnalyzerExtensions;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

internal static partial class Disposable
{
    internal static bool IsPotentiallyAssignableFrom(ExpressionSyntax candidate, SemanticModel semanticModel, CancellationToken cancellationToken) => candidate switch
    {
        { IsMissing: true } => false,
        LiteralExpressionSyntax _ => false,
        BaseObjectCreationExpressionSyntax objectCreation
            => semanticModel.TryGetType(objectCreation, cancellationToken, out var type) &&
               IsAssignableFrom(type, semanticModel.Compilation),
        CollectionExpressionSyntax collectionExpression
            => IsCreatedCollection(collectionExpression, semanticModel, cancellationToken),
        ConditionalExpressionSyntax or SwitchExpressionSyntax
            when semanticModel.GetTypeInfoSafe(candidate, cancellationToken) is { Type: null, ConvertedType: { } convertedType }
            => IsPotentiallyAssignableFrom(convertedType, semanticModel.Compilation),
        _ => semanticModel.TryGetType(candidate, cancellationToken, out var type) &&
             IsPotentiallyAssignableFrom(type, semanticModel.Compilation),
    };

    internal static bool IsPotentiallyAssignableFrom(ITypeSymbol type, Compilation compilation)
    {
        if (type is IErrorTypeSymbol)
        {
            return false;
        }

        if (type is INamedTypeSymbol { TypeArguments: { Length: 1 } arguments } &&
            type == KnownSymbols.ValueTaskOfT)
        {
            return IsAssignableFrom(arguments[0], compilation);
        }

        if (type.IsValueType &&
            !IsAssignableFrom(type, compilation))
        {
            return false;
        }

        if (type.IsSealed &&
            !IsAssignableFrom(type, compilation))
        {
            return false;
        }

        return true;
    }

    internal static bool IsAssignableFrom(ITypeSymbol type, Compilation compilation) => type switch
    {
        null => false,
        //// https://blogs.msdn.microsoft.com/pfxteam/2012/03/25/do-i-need-to-dispose-of-tasks/
        { ContainingNamespace: { MetadataName: "Tasks", ContainingNamespace: { MetadataName: "Threading", ContainingNamespace.MetadataName: "System" } }, MetadataName: "Task" } => false,
        INamedTypeSymbol { ContainingNamespace: { MetadataName: "Tasks", ContainingNamespace: { MetadataName: "Threading", ContainingNamespace.MetadataName: "System" } }, MetadataName: "Task`1", TypeArguments: { Length: 1 } arguments }
            => IsAssignableFrom(arguments[0], compilation),
        { IsRefLikeType: true } => DisposeMethod.IsAccessibleOn(type, compilation),
        ITypeParameterSymbol { AllowsRefLikeType: true } typeParameter => IsAssignableFromConstraint(typeParameter, compilation),
        _ => type.IsAssignableToEither(KnownSymbols.IDisposable, KnownSymbols.IAsyncDisposable, compilation),
    };

    /// <summary>
    /// Check if <paramref name="type"/> implements <see cref="System.IAsyncDisposable"/> but not <see cref="System.IDisposable"/>.
    /// A value of such a type is disposed with await using or DisposeAsync, never with using or Dispose.
    /// </summary>
    internal static bool IsAsyncOnly(ITypeSymbol type, Compilation compilation) => type switch
    {
        null => false,
        { IsRefLikeType: true } => false,
        _ => type.IsAssignableTo(KnownSymbols.IAsyncDisposable, compilation) &&
             !type.IsAssignableTo(KnownSymbols.IDisposable, compilation),
    };

    /// <summary>
    /// Check if the values held by <paramref name="member"/> implement <see cref="System.IAsyncDisposable"/> but not <see cref="System.IDisposable"/>.
    /// A disposable declared type decides. A member declared with a type that is not disposable, such as object, is async-only when every disposable value assigned to it is.
    /// </summary>
    internal static bool IsAsyncOnly(FieldOrProperty member, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        if (IsAssignableFrom(member.Type, semanticModel.Compilation))
        {
            return IsAsyncOnly(member.Type, semanticModel.Compilation);
        }

        using var walker = AssignedValueWalker.Borrow(member.Symbol, semanticModel, cancellationToken);
        using var recursive = RecursiveValues.Borrow(walker.Values, semanticModel, cancellationToken);
        var isAsyncOnly = false;
        recursive.Reset();
        while (recursive.MoveNext())
        {
            if (TypeOf(recursive.Current) is { } type &&
                IsAssignableFrom(type, semanticModel.Compilation))
            {
                if (!IsAsyncOnly(type, semanticModel.Compilation))
                {
                    return false;
                }

                isAsyncOnly = true;
            }
        }

        return isAsyncOnly;

        // A value found by recursion may be in another syntax tree of the compilation.
        ITypeSymbol? TypeOf(ExpressionSyntax value)
        {
            if (value.SyntaxTree == semanticModel.SyntaxTree)
            {
                return semanticModel.GetTypeInfo(value, cancellationToken).Type;
            }

            if (semanticModel.Compilation.ContainsSyntaxTree(value.SyntaxTree))
            {
                return semanticModel.Compilation.GetSemanticModel(value.SyntaxTree).GetTypeInfo(value, cancellationToken).Type;
            }

            return null;
        }
    }

    internal static bool IsNop(ExpressionSyntax candidate, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        if (semanticModel.TryGetSymbol(candidate, cancellationToken, out var symbol) &&
            FieldOrProperty.TryCreate(symbol, out var fieldOrProperty) &&
            fieldOrProperty.IsStatic &&
            IsAssignableFrom(fieldOrProperty.Type, semanticModel.Compilation))
        {
            if (fieldOrProperty.Type == KnownSymbols.Task ||
                symbol == KnownSymbols.RxDisposable.Empty)
            {
                return true;
            }

            using (var walker = ReturnValueWalker.Borrow(candidate, ReturnValueSearch.Recursive, semanticModel, cancellationToken))
            {
                if (walker.Values.Count > 0)
                {
                    return walker.Values.TrySingle(out var value) &&
                           semanticModel.TryGetType(value, cancellationToken, out var type) &&
                           IsNopCore(type);
                }
            }

            using (var walker = AssignedValueWalker.Borrow(symbol, semanticModel, cancellationToken))
            {
                return walker.Values.TrySingle(out var value) &&
                       semanticModel.TryGetType(value, cancellationToken, out var type) &&
                       IsNopCore(type);
            }
        }

        return false;

        bool IsNopCore(ITypeSymbol type)
        {
            return type is { IsSealed: true, BaseType.SpecialType: SpecialType.System_Object } &&
                   type.TryFindSingleMethod("Dispose", out var disposeMethod) &&
                   disposeMethod.Parameters.Length == 0 &&
                   disposeMethod.TrySingleDeclaration(cancellationToken, out MethodDeclarationSyntax? declaration) &&
                   declaration is { Body.Statements.Count: 0, ExpressionBody: null };
        }
    }

    private static bool IsAssignableFromConstraint(ITypeParameterSymbol typeParameter, Compilation compilation)
    {
        // A type parameter that allows ref structs has no conversion to IDisposable, but it is disposable when one of its constraints is.
        foreach (var constraintType in typeParameter.ConstraintTypes)
        {
            if (IsAssignableFrom(constraintType, compilation))
            {
                return true;
            }
        }

        return false;
    }
}
