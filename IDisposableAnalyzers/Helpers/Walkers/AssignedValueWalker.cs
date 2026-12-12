namespace IDisposableAnalyzers;

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Threading;

using Gu.Roslyn.AnalyzerExtensions;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

internal sealed class AssignedValueWalker : PooledWalker<AssignedValueWalker>
{
    private readonly List<ExpressionSyntax> values = new();
    private readonly List<ExpressionSyntax> outValues = new();
    private readonly MemberWalkers memberWalkers = new();
#pragma warning disable RS1024 // Compare symbols correctly
    private readonly HashSet<IParameterSymbol> refParameters = new(ParameterSymbolComparer.Default);
    private readonly HashSet<IParameterSymbol> outParameters = new(ParameterSymbolComparer.Default);
#pragma warning restore RS1024 // Compare symbols correctly
    private readonly PublicMemberWalker publicMemberWalker;
    private readonly CtorArgWalker ctorArgWalker;

    private Context context;
    private SemanticModel semanticModel = null!;
    private CancellationToken cancellationToken;

    private AssignedValueWalker()
    {
        this.publicMemberWalker = new PublicMemberWalker(this);
        this.ctorArgWalker = new CtorArgWalker(this);
    }

    internal ISymbol CurrentSymbol { get; private set; } = null!;

    internal IReadOnlyList<ExpressionSyntax> Values => this.values;

    public override void Visit(SyntaxNode? node)
    {
        if (node is { } &&
            this.context.ShouldVisit(node))
        {
            base.Visit(node);
        }
        else
        {
            // ReSharper disable once RedundantJumpStatement for debugging, useful to set bp here.
            return;
        }
    }

    public override void VisitVariableDeclarator(VariableDeclaratorSyntax node)
    {
        if (node is { Initializer.Value: { } value })
        {
            this.HandleAssignedValue(node, value);
        }

        base.VisitVariableDeclarator(node);
    }

    public override void VisitConstructorDeclaration(ConstructorDeclarationSyntax node)
    {
        if (node.Initializer is null &&
            this.semanticModel.TryGetSymbol(node, this.cancellationToken, out var ctor) &&
            ctor.ContainingType is { BaseType: { } baseType } &&
            Constructor.TryFindDefault(baseType, Search.Recursive, out var baseCtor))
        {
            this.HandleInvoke(baseCtor, null);
        }
        else if (node.Initializer is { } initializer &&
                 this.semanticModel.TryGetSymbol(initializer, this.cancellationToken, out var chained))
        {
            this.HandleInvoke(chained, node.Initializer.ArgumentList);
        }

        base.VisitConstructorDeclaration(node);
    }

    public override void VisitAssignmentExpression(AssignmentExpressionSyntax node)
    {
        if (node is { Left: TupleExpressionSyntax left, Right: TupleExpressionSyntax right })
        {
            this.HandleDeconstruction(left, right);
        }
        else if (node.IsKind(SyntaxKind.SimpleAssignmentExpression) ||
                 node.IsKind(SyntaxKind.CoalesceAssignmentExpression) ||
                 !this.semanticModel.TryGetSymbol(node, this.cancellationToken, out IMethodSymbol? method) ||
                 method.MethodKind != MethodKind.UserDefinedOperator)
        {
            this.HandleAssignedValue(node.Left, node.Right);
        }
        else if (method.IsStatic)
        {
            // The value of a compound assignment with a static user-defined operator is the result of the operator.
            // An instance compound assignment operator changes the instance in place and assigns no value.
            this.HandleAssignedValue(node.Left, node);
        }

        base.VisitAssignmentExpression(node);
    }

    public override void VisitPrefixUnaryExpression(PrefixUnaryExpressionSyntax node)
    {
        switch (node.Kind())
        {
            case SyntaxKind.LogicalNotExpression:
                break;
            default:
                this.HandleAssignedValue(node.Operand, node);
                break;
        }

        base.VisitPrefixUnaryExpression(node);
    }

    public override void VisitPostfixUnaryExpression(PostfixUnaryExpressionSyntax node)
    {
        this.HandleAssignedValue(node.Operand, node);
        base.VisitPostfixUnaryExpression(node);
    }

    // Generated code can chain thousands of calls, so the calls that are the receiver of another one are visited in a loop: a recursion exhausts the stack.
    public override void VisitInvocationExpression(InvocationExpressionSyntax node)
    {
        var chain = new Stack<(InvocationExpressionSyntax Invocation, IMethodSymbol Method)>();
        var current = node;
        while (current is { } &&
               this.semanticModel.TryGetSymbol(current, this.cancellationToken, out var method))
        {
            chain.Push((current, method));
            if (current.Expression is MemberAccessExpressionSyntax { Expression: InvocationExpressionSyntax receiver })
            {
                current = receiver;
            }
            else
            {
                this.Visit(current.Expression);
                current = null;
            }
        }

        while (chain.Count > 0)
        {
            var (invocation, method) = chain.Pop();
            this.Visit(invocation.ArgumentList);
            this.HandleInvocation(invocation, method);
        }
    }

    public override void VisitElementAccessExpression(ElementAccessExpressionSyntax node)
    {
        if (node.Parent is AssignmentExpressionSyntax assignment &&
            this.context.Node is ElementAccessExpressionSyntax &&
            this.semanticModel.TryGetSymbol(node.Expression, this.cancellationToken, out var symbol) &&
            SymbolComparer.Equal(symbol, this.CurrentSymbol))
        {
            this.values.Add(assignment.Right);
            base.VisitElementAccessExpression(node);
        }
    }

    public override void VisitIsPatternExpression(IsPatternExpressionSyntax node)
    {
        this.HandleAssignedValue(node.Pattern, node.Expression);
        base.VisitIsPatternExpression(node);
    }

    public override void VisitCasePatternSwitchLabel(CasePatternSwitchLabelSyntax node)
    {
        if (node.Parent is SwitchSectionSyntax { Parent: SwitchStatementSyntax switchStatement })
        {
            this.HandleAssignedValue(node.Pattern, switchStatement.Expression);
        }

        base.VisitCasePatternSwitchLabel(node);
    }

    internal static AssignedValueWalker Borrow(IPropertySymbol property, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        if (property.TrySingleDeclaration(cancellationToken, out var declaration) &&
            declaration.Parent is TypeDeclarationSyntax typeDeclaration)
        {
            return BorrowCore(property, typeDeclaration, semanticModel, cancellationToken);
        }

        return Borrow(() => new AssignedValueWalker());
    }

    internal static AssignedValueWalker Borrow(IFieldSymbol field, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        if (BackingField.MemberOf(field) is IPropertySymbol property)
        {
            return Borrow(property, semanticModel, cancellationToken);
        }

        if (field.TrySingleDeclaration(cancellationToken, out var declaration) &&
            declaration.Parent is TypeDeclarationSyntax typeDeclaration)
        {
            return BorrowCore(field, typeDeclaration, semanticModel, cancellationToken);
        }

        return Borrow(() => new AssignedValueWalker());
    }

    internal static AssignedValueWalker Borrow(ExpressionSyntax value, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        if (value is ElementAccessExpressionSyntax { Expression: { } expression } elementAccess &&
            semanticModel.TryGetSymbol(expression, cancellationToken, out var symbol))
        {
            return BorrowCore(symbol, elementAccess, semanticModel, cancellationToken);
        }

        if (semanticModel.TryGetSymbol(value, cancellationToken, out symbol))
        {
            return BorrowCore(symbol, value, semanticModel, cancellationToken);
        }

        return Borrow(() => new AssignedValueWalker());
    }

    internal static AssignedValueWalker Borrow(ISymbol symbol, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        switch (symbol)
        {
            case IFieldSymbol field:
                return Borrow(field, semanticModel, cancellationToken);
            case IPropertySymbol property:
                return Borrow(property, semanticModel, cancellationToken);
            case ILocalSymbol _:
            case IParameterSymbol _:
                if (symbol.TrySingleDeclaration(cancellationToken, out SyntaxNode? declaration) &&
                    declaration.TryFirstAncestor(out MemberDeclarationSyntax? memberDeclaration))
                {
                    return BorrowCore(symbol, memberDeclaration, semanticModel, cancellationToken);
                }

                break;
        }

        return Borrow(() => new AssignedValueWalker());
    }

    internal static AssignedValueWalker Borrow(ISymbol symbol, ExpressionSyntax context, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        return BorrowCore(symbol, context, semanticModel, cancellationToken);
    }

    // Adds the arguments of a call of the method for the values that are parameters of the method.
    internal void AddArgumentValues(IMethodSymbol method, ArgumentListSyntax argumentList)
    {
        var count = this.values.Count;
        for (var i = 0; i < count; i++)
        {
            this.values.Add(ArgumentValue(this.values[i], method, argumentList, this.cancellationToken));
        }
    }

    internal void HandleInvoke(IMethodSymbol method, ArgumentListSyntax? argumentList)
    {
        if (!this.CanBeAssignedBy(argumentList))
        {
            return;
        }

        if (method.Parameters.TryFirst(x => x.RefKind != RefKind.None, out _) ||
            this.CurrentSymbol.ContainingType?.IsAssignableTo(method.ContainingType, this.semanticModel.Compilation) == true)
        {
            if (TryGetWalker(out var walker))
            {
                foreach (var value in walker!.values)
                {
                    this.values.Add(ArgumentValue(value, method, argumentList, this.cancellationToken));
                }

                foreach (var outValue in walker.outValues)
                {
                    this.values.Add(ArgumentValue(outValue, method, argumentList, this.cancellationToken));
                }
            }
            else if (argumentList != null)
            {
                foreach (var outParameter in this.outParameters)
                {
                    foreach (var argument in argumentList.Arguments)
                    {
                        if (argument.RefOrOutKeyword.IsKind(SyntaxKind.OutKeyword) &&
                            argument.Expression is IdentifierNameSyntax identifierName &&
                            identifierName.Identifier.Text == outParameter.Name)
                        {
                            this.outValues.Add(ArgumentValue(argument.Expression, method, argumentList, this.cancellationToken));
                        }
                    }
                }

                if (this.CurrentSymbol.IsEitherKind(SymbolKind.Local, SymbolKind.Parameter))
                {
                    foreach (var argument in argumentList.Arguments)
                    {
                        if (argument.Expression is IdentifierNameSyntax identifierName &&
                            identifierName.Identifier.Text == this.CurrentSymbol.Name &&
                            argument.RefOrOutKeyword.IsEither(SyntaxKind.RefKeyword, SyntaxKind.OutKeyword))
                        {
                            this.values.Add(ArgumentValue(argument.Expression, method, argumentList, this.cancellationToken));
                        }
                    }
                }
            }
        }

        bool TryGetWalker(out AssignedValueWalker? result)
        {
            result = null;
            if (TryGetKey(out var key))
            {
                if (this.memberWalkers.TryGetValue(key!, out result))
                {
                    return false;
                }

                if (method.TrySingleDeclaration(this.cancellationToken, out BaseMethodDeclarationSyntax? declaration))
                {
                    result = Borrow(() => new AssignedValueWalker());
                    this.memberWalkers.Add(key!, result);
                    result.CurrentSymbol = this.CurrentSymbol;
                    result.semanticModel = this.semanticModel;
                    result.cancellationToken = this.cancellationToken;
                    result.context = this.context.Node.TryFirstAncestor<ConstructorDeclarationSyntax>(out _)
                        ? this.context
                        : new Context(declaration, null);
                    result.memberWalkers.Root = this.memberWalkers.Root;
                    if (argumentList != null)
                    {
                        foreach (var argument in argumentList.Arguments)
                        {
                            if (argument.RefOrOutKeyword.IsKind(SyntaxKind.RefKeyword) &&
                                TryGetMatchingParameter(argument, out var parameter))
                            {
                                result.refParameters.Add(parameter!);
                            }
                            else if (argument.RefOrOutKeyword.IsKind(SyntaxKind.OutKeyword) &&
                                     TryGetMatchingParameter(argument, out parameter))
                            {
                                result.outParameters.Add(parameter!);
                            }
                        }
                    }

                    result.Visit(declaration);
                }
            }

            return result != null;

            bool TryGetMatchingParameter(ArgumentSyntax argument, out IParameterSymbol? parameter)
            {
                parameter = null;
                return this.IsTracked(argument.Expression) &&
                       method.TryFindParameter(argument, out parameter);
            }

            bool TryGetKey(out SyntaxNode? node)
            {
                if (argumentList != null)
                {
                    node = argumentList;
                    return true;
                }

                return method.TrySingleDeclaration(this.cancellationToken, out node);
            }
        }
    }

    internal void RemoveAll(Predicate<ExpressionSyntax> match)
    {
        this.values.RemoveAll(match);
    }

    protected override void Clear()
    {
        this.values.Clear();
        this.outValues.Clear();
        this.refParameters.Clear();
        this.outParameters.Clear();
        this.CurrentSymbol = null!;
        this.context = default;
        this.semanticModel = null!;
        this.cancellationToken = CancellationToken.None;
        this.memberWalkers.Clear();
    }

    // The argument or the default value if the value is a parameter of the method.
    private static ExpressionSyntax ArgumentValue(ExpressionSyntax value, IMethodSymbol method, ArgumentListSyntax? argumentList, CancellationToken cancellationToken)
    {
        if (value is IdentifierNameSyntax identifierName &&
            method.TryFindParameter(identifierName.Identifier.ValueText, out var parameter) &&
            parameter.RefKind != RefKind.Out)
        {
            if (argumentList != null &&
                argumentList.TryFind(parameter, out var argument))
            {
                return argument.Expression;
            }

            if (parameter.HasExplicitDefaultValue &&
                parameter.TrySingleDeclaration(cancellationToken, out var parameterDeclaration) &&
                parameterDeclaration is { Default.Value: { } defaultValue })
            {
                return defaultValue;
            }
        }

        return value;
    }

    private static bool IsInObjectInitializer(AssignmentExpressionSyntax assignment)
    {
        return assignment.Parent is InitializerExpressionSyntax { RawKind: (int)SyntaxKind.ObjectInitializerExpression, Parent: BaseObjectCreationExpressionSyntax };
    }

    private static bool IsInWithInitializer(AssignmentExpressionSyntax assignment)
    {
        return assignment.Parent is InitializerExpressionSyntax { Parent: WithExpressionSyntax };
    }

    private static bool IsCopyConstructor(IMethodSymbol constructor)
    {
        return constructor is { IsStatic: false, ContainingType: { IsRecord: true, TypeKind: TypeKind.Class }, Parameters: { Length: 1 } parameters } &&
               TypeSymbolComparer.Equal(parameters[0].Type, constructor.ContainingType);
    }

    // The copy constructor written for the record, or else the one of the nearest base record that has one.
    private static ConstructorDeclarationSyntax? FindCopyConstructor(ITypeSymbol? type, CancellationToken cancellationToken)
    {
        for (var current = type as INamedTypeSymbol; current is { IsRecord: true, TypeKind: TypeKind.Class }; current = current.BaseType)
        {
            foreach (var constructor in current.InstanceConstructors)
            {
                if (IsCopyConstructor(constructor) &&
                    constructor.TrySingleDeclaration(cancellationToken, out ConstructorDeclarationSyntax? declaration))
                {
                    return declaration;
                }
            }
        }

        return null;
    }

    private static AssignedValueWalker BorrowCore(ISymbol symbol, SyntaxNode context, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        var pooled = Borrow(() => new AssignedValueWalker());
        pooled.CurrentSymbol = BackingField.MemberOf(symbol);
        pooled.context = Context.Create(context, symbol, cancellationToken);
        pooled.semanticModel = semanticModel;
        pooled.cancellationToken = cancellationToken;
        var location = pooled.CacheLocation();
        if (AssignedValueCache.TryGet(semanticModel.Compilation, pooled.CurrentSymbol, location, out var cached))
        {
            pooled.values.AddRange(cached);
            return pooled;
        }

        pooled.Run();
        pooled.values.PurgeDuplicates();
        AssignedValueCache.Add(semanticModel.Compilation, pooled.CurrentSymbol, location, pooled.values);
        return pooled;
    }

    // Interlocked.Exchange(ref location, value) and Interlocked.CompareExchange(ref location, value, comparand) assign value to location.
    private static (ExpressionSyntax Location, ExpressionSyntax Value)? InterlockedExchanged(IMethodSymbol method, InvocationExpressionSyntax invocation)
    {
        if (InterlockedExchange.TryGetArguments(method, invocation, out var location, out var value))
        {
            return (location.Expression, value.Expression);
        }

        return null;
    }

    // The values of a member are the same everywhere in a type, except in constructors, in object and with initializers and for the elements of a collection.
    private SyntaxNode CacheLocation()
    {
        if (this.CurrentSymbol.IsEitherKind(SymbolKind.Field, SymbolKind.Property) &&
            this.context.Node is not ElementAccessExpressionSyntax &&
            this.AssignmentOfContext() is not { Parent: InitializerExpressionSyntax } &&
            !this.context.Node.TryFirstAncestorOrSelf<ConstructorDeclarationSyntax>(out _) &&
            this.context.Node.TryFirstAncestorOrSelf(out TypeDeclarationSyntax? containingType))
        {
            return containingType;
        }

        return this.context.Node;
    }

    // A method can only assign a local or a parameter of its caller that is passed to it by ref or out.
    // A nested function can also assign the ones it captures, but it is walked as a part of the member that contains it.
    private bool CanBeAssignedBy(ArgumentListSyntax? argumentList)
    {
        if (!this.CurrentSymbol.IsEitherKind(SymbolKind.Local, SymbolKind.Parameter) ||
            IsPrimaryConstructorParameter(this.CurrentSymbol))
        {
            return true;
        }

        if (argumentList != null)
        {
            foreach (var argument in argumentList.Arguments)
            {
                if (argument.RefOrOutKeyword.IsEither(SyntaxKind.RefKeyword, SyntaxKind.OutKeyword) &&
                    this.IsTracked(argument.Expression))
                {
                    return true;
                }
            }
        }

        return false;

        // Any member of the type can assign it.
        static bool IsPrimaryConstructorParameter(ISymbol symbol)
        {
            return symbol is IParameterSymbol { ContainingSymbol: IMethodSymbol { MethodKind: MethodKind.Constructor, DeclaringSyntaxReferences: { Length: 1 } references } } &&
                   references[0].GetSyntax() is TypeDeclarationSyntax;
        }
    }

    // The symbol that is looked up, or a ref or out parameter that stands for it in the method that is walked.
    private bool IsTracked(ExpressionSyntax expression)
    {
        return this.semanticModel.TryGetSymbol(expression, this.cancellationToken, out var candidate) &&
               (SymbolComparer.Equal(candidate, this.CurrentSymbol) ||
                (candidate is IParameterSymbol parameter &&
                 (this.refParameters.Contains(parameter) ||
                  this.outParameters.Contains(parameter))));
    }

    private void HandleInvocation(InvocationExpressionSyntax node, IMethodSymbol method)
    {
        if (this.context.Node is ElementAccessExpressionSyntax &&
            method.Name == "Add" &&
            MemberPath.TrySingle(node, out var memberIdentifier) &&
            memberIdentifier.Parent is IdentifierNameSyntax member &&
            this.semanticModel.TryGetSymbol(member, this.cancellationToken, out var memberSymbol) &&
            SymbolComparer.Equal(memberSymbol, this.CurrentSymbol))
        {
            if (method.Parameters.TrySingle(out var parameter) &&
                node.TryFindArgument(parameter, out var argument))
            {
                this.values.Add(argument.Expression);
            }
            else if (method.Parameters.Length == 2 &&
                     method.ContainingType.IsAssignableTo(KnownSymbols.IDictionary, this.semanticModel.Compilation) &&
                     method.TryFindParameter("value", out parameter) &&
                     node.TryFindArgument(parameter, out argument))
            {
                this.values.Add(argument.Expression);
            }
        }

        if (InterlockedExchanged(method, node) is { } exchanged)
        {
            this.HandleAssignedValue(exchanged.Location, exchanged.Value);
        }

        this.HandleInvoke(method, node.ArgumentList);
    }

    private void Run()
    {
        System.Diagnostics.Debug.Assert(this.CurrentSymbol is { }, "this.CurrentSymbol is { }");
        if (this.CurrentSymbol is ILocalSymbol local &&
            local.TrySingleDeclaration(this.cancellationToken, out var declaration) &&
            Scope(declaration) is { } localScope)
        {
            this.Visit(localScope);
        }
        else if (this.CurrentSymbol.Kind == SymbolKind.Discard &&
                 Scope(this.context.Node) is { } discardScope)
        {
            this.Visit(discardScope);
        }
        else if (this.CurrentSymbol.Kind == SymbolKind.Parameter &&
                 Scope(this.context.Node) is { } parameterScope)
        {
            this.Visit(parameterScope);
        }
        else if (this.CurrentSymbol.IsEitherKind(SymbolKind.Field, SymbolKind.Property) &&
                 this.WithExpression() is { } withExpression)
        {
            this.VisitCopyConstructor(withExpression);
        }
        else if (this.CurrentSymbol.IsEitherKind(SymbolKind.Field, SymbolKind.Property) &&
                 this.NewInstance() is { } newInstance)
        {
            this.VisitNewInstance(newInstance);
        }
        else if (this.CurrentSymbol.IsEitherKind(SymbolKind.Field, SymbolKind.Property) &&
                 this.context.Node.TryFirstAncestorOrSelf(out TypeDeclarationSyntax? containingTypeDeclaration) &&
                 this.semanticModel.GetNamedType(containingTypeDeclaration, this.cancellationToken) is { } containingType)
        {
            var isInCopyConstructor = this.IsInCopyConstructor();
            if (this.CurrentSymbol is IFieldSymbol &&
                !isInCopyConstructor &&
                this.CurrentSymbol.TrySingleDeclaration(this.cancellationToken, out FieldDeclarationSyntax? fieldDeclarationSyntax))
            {
                this.Visit(fieldDeclarationSyntax);
            }
            else if (this.CurrentSymbol is IPropertySymbol property &&
                     this.CurrentSymbol.TrySingleDeclaration(this.cancellationToken, out PropertyDeclarationSyntax? propertyDeclaration))
            {
                if (propertyDeclaration.Initializer != null &&
                    !isInCopyConstructor)
                {
                    this.values.Add(propertyDeclaration.Initializer.Value);
                }

                // With the field keyword, the getter can assign the backing field, for example with field ??= new().
                if (!propertyDeclaration.IsAutoProperty() &&
                    property.IsAutoProperty() &&
                    Scope(this.context.Node) is not ConstructorDeclarationSyntax)
                {
                    if (propertyDeclaration.ExpressionBody is { } expressionBody)
                    {
                        this.Visit(expressionBody);
                    }
                    else if (propertyDeclaration.TryGetGetter(out var getter))
                    {
                        this.Visit(getter);
                    }
                }
            }

            if (this.context.Node.TryFirstAncestorOrSelf<ConstructorDeclarationSyntax>(out var contextCtor))
            {
                this.Visit(contextCtor);
                if (contextCtor.ParameterList is { Parameters.Count: > 0 } parameterList &&
                    this.semanticModel.TryGetSymbol(contextCtor, this.cancellationToken, out var contextCtorSymbol))
                {
                    using var ctorWalker = ConstructorsWalker.Borrow(containingTypeDeclaration, this.semanticModel, this.cancellationToken);
                    foreach (var creation in ctorWalker.ObjectCreations)
                    {
                        if (this.semanticModel.GetSymbolSafe(creation, this.cancellationToken) is IMethodSymbol called &&
                            TypeSymbolComparer.Equal(called.ContainingType, this.CurrentSymbol.ContainingType))
                        {
                            this.VisitCallOfConstructor(contextCtorSymbol, called, creation.ArgumentList);
                        }
                    }

                    using var recursion = Recursion.Borrow(containingType, this.semanticModel, this.cancellationToken);
                    foreach (var ctor in ctorWalker.NonPrivateCtors)
                    {
                        if (ctor.Initializes(contextCtorSymbol, recursion))
                        {
                            this.ctorArgWalker.Visit(ctor);
                        }
                    }

                    if (contextCtor.Modifiers.Any(SyntaxKind.PrivateKeyword))
                    {
                        this.values.RemoveAll(
                            x => x is IdentifierNameSyntax identifierName &&
                                 x.TryFirstAncestorOrSelf<ConstructorDeclarationSyntax>(out var ctor) &&
                                 ctor == contextCtor &&
                                 parameterList.TryFind(identifierName.Identifier.ValueText, out _));
                    }
                }
            }
            else
            {
                using var ctorWalker = ConstructorsWalker.Borrow(containingTypeDeclaration, this.semanticModel, this.cancellationToken);
                foreach (var creation in ctorWalker.ObjectCreations)
                {
                    if (this.semanticModel.GetSymbolSafe(creation, this.cancellationToken) is { } method)
                    {
                        this.HandleInvoke(method, creation.ArgumentList);
                    }

                    this.VisitObjectCreationExpression(creation);
                }

                foreach (var ctor in ctorWalker.NonPrivateCtors)
                {
                    this.Visit(ctor);
                }
            }

            if (this.CurrentSymbol is IFieldSymbol { IsReadOnly: false } or IPropertySymbol { IsReadOnly: false })
            {
                if (Scope(this.context.Node) is { } and not ConstructorDeclarationSyntax)
                {
                    while (containingType != null &&
                           containingType.IsAssignableTo(this.CurrentSymbol.ContainingType, this.semanticModel.Compilation))
                    {
                        foreach (var reference in containingType.DeclaringSyntaxReferences)
                        {
                            // The compilation unit of top-level statements is also a declaration of Program.
                            if (reference.GetSyntax(this.cancellationToken) is TypeDeclarationSyntax typeDeclaration)
                            {
                                this.publicMemberWalker.Visit(typeDeclaration);
                            }
                        }

                        containingType = containingType.BaseType;
                    }
                }
            }
        }

        SyntaxNode? Scope(SyntaxNode location)
        {
            if (location is SingleVariableDesignationSyntax designation &&
                this.context.Node is ExpressionSyntax expression &&
                expression.Kind() != SyntaxKind.DeclarationExpression &&
                expression.Contains(designation))
            {
                return null;
            }

            return (SyntaxNode?)location.FirstAncestorOrSelf<AnonymousFunctionExpressionSyntax>() ??
                                location.FirstAncestorOrSelf<MemberDeclarationSyntax>();
        }
    }

    // The expression new C { Member = value } of which the context is the member.
    private BaseObjectCreationExpressionSyntax? NewInstance()
    {
        return this.AssignmentOfContext() is { Parent: InitializerExpressionSyntax { RawKind: (int)SyntaxKind.ObjectInitializerExpression, Parent: BaseObjectCreationExpressionSyntax creation } }
            ? creation
            : null;
    }

    // new C { Member = value }: only the initializer of the member and the constructor that is called have assigned the member of the new instance before.
    private void VisitNewInstance(BaseObjectCreationExpressionSyntax creation)
    {
        this.context = new Context(creation, null);
        if (this.CurrentSymbol is IFieldSymbol &&
            this.CurrentSymbol.TrySingleDeclaration(this.cancellationToken, out FieldDeclarationSyntax? fieldDeclaration))
        {
            this.Visit(fieldDeclaration);
        }
        else if (this.CurrentSymbol is IPropertySymbol &&
                 this.CurrentSymbol.TrySingleDeclaration(this.cancellationToken, out PropertyDeclarationSyntax? propertyDeclaration) &&
                 propertyDeclaration.Initializer is { } initializer)
        {
            this.values.Add(initializer.Value);
        }

        if (this.semanticModel.GetSymbolSafe(creation, this.cancellationToken) is IMethodSymbol constructor)
        {
            this.VisitConstructor(constructor, creation.ArgumentList);
        }

        // The assignments of other initializers are to the members of other instances.
        this.values.RemoveAll(x => x.Parent is AssignmentExpressionSyntax assignment && (IsInObjectInitializer(assignment) || IsInWithInitializer(assignment)));
    }

    private void VisitConstructor(IMethodSymbol constructor, ArgumentListSyntax? argumentList)
    {
        if (!constructor.TrySingleDeclaration(this.cancellationToken, out SyntaxNode? declaration))
        {
            // The constructor that the compiler declares calls the one of the base type.
            if (constructor.ContainingType.BaseType is { } baseType &&
                Constructor.TryFindDefault(baseType, Search.Recursive, out var baseConstructor))
            {
                this.VisitConstructor(baseConstructor, null);
            }
        }
        else if (declaration is TypeDeclarationSyntax { BaseList.Types: { Count: > 0 } baseTypes })
        {
            if (baseTypes[0] is PrimaryConstructorBaseTypeSyntax primaryBase &&
                this.semanticModel.SemanticModelFor(primaryBase)?.GetSymbolInfo(primaryBase, this.cancellationToken).Symbol is IMethodSymbol primaryBaseConstructor)
            {
                this.VisitConstructor(primaryBaseConstructor, primaryBase.ArgumentList);
            }
        }
        else if (TypeSymbolComparer.Equal(constructor.ContainingType, this.CurrentSymbol.ContainingType))
        {
            this.HandleInvoke(constructor, argumentList);
        }
        else
        {
            this.Visit(declaration);
        }
    }

    // Finds the values that the constructor gets when the called one is this constructor, or runs it through this(...).
    // Another constructor runs on another instance, and the body of one that has this(...) runs after the constructor.
    private void VisitCallOfConstructor(IMethodSymbol constructor, IMethodSymbol called, ArgumentListSyntax? argumentList)
    {
        var calls = new List<(IMethodSymbol Method, ArgumentListSyntax? ArgumentList)>();
        while (!MethodSymbolComparer.Equal(called, constructor))
        {
            // The compiler rejects constructors that call each other, but the analyzer runs on such code.
            if (calls.Exists(x => MethodSymbolComparer.Equal(x.Method, called)) ||
                !called.TrySingleDeclaration(this.cancellationToken, out ConstructorDeclarationSyntax? declaration) ||
                declaration.Initializer is not { RawKind: (int)SyntaxKind.ThisConstructorInitializer } initializer ||
                this.semanticModel.GetSymbolSafe(initializer, this.cancellationToken) is not { } chained)
            {
                return;
            }

            calls.Add((called, argumentList));
            called = chained;
            argumentList = initializer.ArgumentList;
        }

        var start = this.values.Count;
        this.HandleInvoke(constructor, argumentList);
        for (var i = calls.Count - 1; i >= 0; i--)
        {
            for (var j = start; j < this.values.Count; j++)
            {
                this.values[j] = ArgumentValue(this.values[j], calls[i].Method, calls[i].ArgumentList, this.cancellationToken);
            }
        }
    }

    // The assignment of which the context is the member, or the assignment itself.
    private AssignmentExpressionSyntax? AssignmentOfContext()
    {
        return this.context.Node switch
        {
            AssignmentExpressionSyntax assignment => assignment,
            IdentifierNameSyntax { Parent: AssignmentExpressionSyntax assignment } member
                when assignment.Left == member
                => assignment,
            _ => null,
        };
    }

    // A copy constructor does not run the initializers of the members.
    private bool IsInCopyConstructor()
    {
        return this.context.Node.TryFirstAncestorOrSelf<ConstructorDeclarationSyntax>(out var declaration) &&
               this.semanticModel.TryGetSymbol(declaration, this.cancellationToken, out var constructor) &&
               IsCopyConstructor(constructor);
    }

    // The expression x with { Member = value } of which the context is the member.
    private WithExpressionSyntax? WithExpression()
    {
        return this.AssignmentOfContext()?.Parent?.Parent as WithExpressionSyntax;
    }

    // x with { Member = value }: only the copy constructor has assigned the member of the copy before.
    private void VisitCopyConstructor(WithExpressionSyntax withExpression)
    {
        if (FindCopyConstructor(this.semanticModel.GetTypeInfo(withExpression.Expression, this.cancellationToken).Type, this.cancellationToken) is { } copyConstructor)
        {
            this.context = new Context(copyConstructor, null);
            this.Visit(copyConstructor);

            // The original keeps the values that are copied from it.
            this.values.RemoveAll(x => IsCopied(x));
        }

        static bool IsCopied(ExpressionSyntax value)
        {
            return value is MemberAccessExpressionSyntax { Expression: IdentifierNameSyntax original } &&
                   value.TryFirstAncestor<ConstructorDeclarationSyntax>(out var constructor) &&
                   constructor.ParameterList.TryFind(original.Identifier.ValueText, out _);
        }
    }

    private void HandleDeconstruction(TupleExpressionSyntax left, TupleExpressionSyntax right)
    {
        if (left.Arguments.Count != right.Arguments.Count)
        {
            return;
        }

        for (var i = 0; i < left.Arguments.Count; i++)
        {
            if (left.Arguments[i].Expression is TupleExpressionSyntax nestedLeft &&
                right.Arguments[i].Expression is TupleExpressionSyntax nestedRight)
            {
                this.HandleDeconstruction(nestedLeft, nestedRight);
            }
            else
            {
                this.HandleAssignedValue(left.Arguments[i].Expression, right.Arguments[i].Expression);
            }
        }
    }

    private void HandleAssignedValue(SyntaxNode assigned, ExpressionSyntax value)
    {
        if (assigned is VariableDeclaratorSyntax declarator &&
            declarator.Identifier.ValueText != this.CurrentSymbol.Name)
        {
            return;
        }

        if (this.CurrentSymbol.IsEitherKind(SymbolKind.Local, SymbolKind.Parameter) &&
            assigned is DeclarationPatternSyntax { Designation: SingleVariableDesignationSyntax singleVariableDesignation } &&
            singleVariableDesignation.Identifier.ValueText == this.CurrentSymbol.Name)
        {
            this.values.Add(value);
            return;
        }

        if (this.CurrentSymbol.IsEitherKind(SymbolKind.Local, SymbolKind.Parameter) &&
            assigned is MemberAccessExpressionSyntax)
        {
            return;
        }

        if (this.context.Node is ElementAccessExpressionSyntax)
        {
            switch (value)
            {
                case ArrayCreationExpressionSyntax arrayCreation:
                    {
                        if (arrayCreation.Initializer is null)
                        {
                            return;
                        }

                        foreach (var item in arrayCreation.Initializer.Expressions)
                        {
                            this.values.Add(item);
                        }
                    }

                    break;

                case ObjectCreationExpressionSyntax objectCreation:
                    {
                        if (objectCreation.Initializer is null)
                        {
                            return;
                        }

                        foreach (var item in objectCreation.Initializer.Expressions)
                        {
                            if (item is InitializerExpressionSyntax kvp)
                            {
                                if (kvp.Expressions.Count == 2)
                                {
                                    this.values.Add(kvp.Expressions[1]);
                                }
                            }
                            else if (item is AssignmentExpressionSyntax assignment)
                            {
                                this.values.Add(assignment.Right);
                            }
                            else
                            {
                                this.values.Add(item);
                            }
                        }
                    }

                    break;

                case InitializerExpressionSyntax initializer:
                    {
                        foreach (var item in initializer.Expressions)
                        {
                            this.values.Add(item);
                        }
                    }

                    break;
                default:
                    return;
            }

            return;
        }

        if (TryGetSetterWalker(out var setterWalker))
        {
            foreach (var nested in setterWalker!.values)
            {
                if (nested is IdentifierNameSyntax identifierName &&
                    identifierName.Identifier.ValueText == "value")
                {
                    this.values.Add(value);
                }
                else
                {
                    this.values.Add(nested);
                }
            }

            return;
        }

        if (this.semanticModel.TryGetSymbol(assigned, this.cancellationToken, out ISymbol? assignedSymbol))
        {
            if (BackingField.MemberOf(assignedSymbol).IsEquivalentTo(this.CurrentSymbol))
            {
                this.values.Add(value);
            }

            if (assignedSymbol is IParameterSymbol parameter)
            {
                if (this.outParameters.Contains(parameter))
                {
                    this.outValues.Add(value);
                }

                if (this.refParameters.Contains(parameter))
                {
                    this.values.Add(value);
                }
            }
        }

        bool TryGetSetterWalker(out AssignedValueWalker? walker)
        {
            walker = null;
            if (!this.CurrentSymbol.IsEitherKind(SymbolKind.Field, SymbolKind.Property))
            {
                return false;
            }

            if (TryGetProperty(out var property))
            {
                if (this.memberWalkers.TryGetValue(value, out walker))
                {
                    return false;
                }

                if (property!.TrySingleDeclaration(this.cancellationToken, out var declaration) &&
                    declaration.TryGetSetter(out var setter))
                {
                    walker = Borrow(() => new AssignedValueWalker());
                    this.memberWalkers.Add(value, walker);
                    walker.CurrentSymbol = this.CurrentSymbol;
                    walker.semanticModel = this.semanticModel;
                    walker.cancellationToken = this.cancellationToken;
                    walker.context = new Context(setter, null);
                    walker.memberWalkers.Root = this.memberWalkers.Root;
                    walker.Visit(setter);
                }
            }

            return walker != null;

            bool TryGetProperty(out IPropertySymbol? result)
            {
                result = null;
                return assigned is ExpressionSyntax assignedExpression &&
                       MemberPath.TrySingle(assignedExpression, out var assignedMember) &&
                       assignedMember.ValueText != this.CurrentSymbol.Name &&
                       this.CurrentSymbol.ContainingType.TryFindPropertyRecursive(assignedMember.ValueText, out result);
            }
        }
    }

    private readonly struct Context
    {
        internal readonly SyntaxNode Node;
        private readonly StatementSyntax? stopAt;

        internal Context(SyntaxNode node, StatementSyntax? stopAt)
        {
            this.Node = node;
            this.stopAt = stopAt;
        }

        internal static Context Create(SyntaxNode node, ISymbol symbol, CancellationToken cancellationToken)
        {
            return new Context(node, GetStopAt(node, symbol, cancellationToken));
        }

        internal bool ShouldVisit(SyntaxNode node)
        {
            if (this.stopAt is { } stopAtStatement &&
                node is StatementSyntax statement)
            {
                return statement.IsExecutedBefore(stopAtStatement) != ExecutedBefore.No;
            }

            return true;
        }

        private static StatementSyntax? GetStopAt(SyntaxNode? location, ISymbol symbol, CancellationToken cancellationToken)
        {
            if (location is null)
            {
                return null;
            }

            if (symbol.IsEitherKind(SymbolKind.Field, SymbolKind.Property) &&
                !location.TryFirstAncestor<ConstructorDeclarationSyntax>(out _))
            {
                return null;
            }

            if (location.TryFirstAncestor(out AnonymousFunctionExpressionSyntax? anonymous) &&
                !IsDeclaredIn(anonymous) &&
                anonymous.TryFirstAncestor(out StatementSyntax? statement))
            {
                return Next(statement);
            }

            if (location.Parent is ArgumentSyntax argument &&
                !argument.RefOrOutKeyword.IsKind(SyntaxKind.None) &&
                location.TryFirstAncestor(out statement))
            {
                return Next(statement);
            }

            return location.FirstAncestorOrSelf<StatementSyntax>();

            bool IsDeclaredIn(AnonymousFunctionExpressionSyntax lambda)
            {
                if (symbol is ILocalSymbol local &&
                    local.TrySingleDeclaration(cancellationToken, out var declaration))
                {
                    return lambda.Contains(declaration);
                }

                return false;
            }

            static StatementSyntax? Next(StatementSyntax current)
            {
                if (current.Parent is BlockSyntax block &&
                    block.Statements.TryElementAt(block.Statements.IndexOf(current) + 1, out var next))
                {
                    return next;
                }

                return null;
            }
        }
    }

    private class PublicMemberWalker : CSharpSyntaxWalker
    {
        private readonly AssignedValueWalker inner;

        internal PublicMemberWalker(AssignedValueWalker inner)
        {
            this.inner = inner;
        }

        public override void VisitConstructorDeclaration(ConstructorDeclarationSyntax node)
        {
            // Don't walk ctor.
        }

        public override void VisitPropertyDeclaration(PropertyDeclarationSyntax node)
        {
            if (!node.Modifiers.Any(SyntaxKind.PrivateKeyword))
            {
                base.VisitPropertyDeclaration(node);
            }
        }

        public override void VisitMethodDeclaration(MethodDeclarationSyntax node)
        {
            if (!node.Modifiers.Any(SyntaxKind.PrivateKeyword))
            {
                this.inner.VisitMethodDeclaration(node);
            }
        }

        public override void VisitAccessorDeclaration(AccessorDeclarationSyntax node)
        {
            if (!node.Modifiers.Any(SyntaxKind.PrivateKeyword))
            {
                this.inner.VisitAccessorDeclaration(node);
            }
        }

        public override void VisitArrowExpressionClause(ArrowExpressionClauseSyntax node)
        {
            this.inner.VisitArrowExpressionClause(node);
        }
    }

    private class CtorArgWalker : CSharpSyntaxWalker
    {
        private readonly AssignedValueWalker inner;

        internal CtorArgWalker(AssignedValueWalker inner)
        {
            this.inner = inner;
        }

        public override void VisitConstructorDeclaration(ConstructorDeclarationSyntax node)
        {
            if (node.Initializer is { } initializer &&
                this.inner.semanticModel.TryGetSymbol(initializer, this.inner.cancellationToken, out var chained) &&
                TypeSymbolComparer.Equal(chained.ContainingType, this.inner.CurrentSymbol.ContainingType))
            {
                this.inner.HandleInvoke(chained, node.Initializer.ArgumentList);
            }
        }
    }

    private class MemberWalkers
    {
        private readonly Dictionary<SyntaxNode, AssignedValueWalker> map = new();

        // The walkers of nested calls share the map of the first one.
        [AllowNull]
        internal MemberWalkers Root { get => field ?? this; set; }

        private Dictionary<SyntaxNode, AssignedValueWalker> Map => this.Root.map;

        internal void Add(SyntaxNode location, AssignedValueWalker walker)
        {
            this.Map.Add(location, walker);
        }

        internal bool TryGetValue(SyntaxNode location, [NotNullWhen(true)] out AssignedValueWalker? walker)
        {
            return this.Map.TryGetValue(location, out walker);
        }

        internal void Clear()
        {
            foreach (var walker in this.map.Values)
            {
                ((IDisposable)walker)?.Dispose();
            }

            this.map.Clear();
            this.Root = null;
        }
    }
}
