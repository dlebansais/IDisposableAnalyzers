namespace IDisposableAnalyzers;

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;

using Gu.Roslyn.AnalyzerExtensions;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
internal class AssignmentAnalyzer : DiagnosticAnalyzer
{
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = ImmutableArray.Create(
        Descriptors.IDISP001DisposeCreated,
        Descriptors.IDISP003DisposeBeforeReassigning,
        Descriptors.IDISP008DoNotMixInjectedAndCreatedForMember);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(start =>
        {
            OwnershipTransfer.Register(start.Compilation, start.Options, start.CancellationToken);
            start.RegisterSyntaxNodeAction(c => Handle(c), SyntaxKind.SimpleAssignmentExpression);
            start.RegisterSyntaxNodeAction(c => HandleCoalesce(c), SyntaxKind.CoalesceAssignmentExpression);
        });
    }

    // The previous value of the member is disposed before, disposed after through a local, owned by something else, or the assignment runs only when it is null.
    // The assigned expression is the one that is written at the location.
    internal static bool IsPreviousValueHandled(ISymbol assignedSymbol, ExpressionSyntax assigned, ExpressionSyntax location, SemanticModel semanticModel, CancellationToken cancellationToken, RefArgumentEffects? refArgumentEffects = null)
    {
        if (Disposable.IsDisposedBefore(assignedSymbol, location, semanticModel, cancellationToken, refArgumentEffects))
        {
            return true;
        }

        if (FieldOrProperty.TryCreate(assignedSymbol, out var fieldOrProperty))
        {
            if (location.FirstAncestor<TypeDeclarationSyntax>() is { } containingType &&
                InitializeAndCleanup.IsAssignedAndDisposed(fieldOrProperty, containingType, semanticModel, cancellationToken))
            {
                return true;
            }

            if (InitializeAndCleanup.IsFirstValueInInitializeAndDisposed(fieldOrProperty, location, semanticModel, cancellationToken))
            {
                return true;
            }

            if (Disposable.IsAssignedWithInjected(fieldOrProperty.Symbol, location, semanticModel, cancellationToken))
            {
                return true;
            }
        }

        if (IsNullChecked(assignedSymbol, assigned, location, semanticModel, cancellationToken))
        {
            return true;
        }

        return (AssignedLocal() is { } local &&
                Disposable.DisposesAfter(local, location, semanticModel, cancellationToken)) ||
               Disposable.IsHandedOffBefore(assignedSymbol, assigned, location, semanticModel, cancellationToken);

        ILocalSymbol? AssignedLocal()
        {
            if (location.TryFirstAncestor(out MemberDeclarationSyntax? memberDeclaration))
            {
                using var walker = VariableDeclaratorWalker.Borrow(memberDeclaration);
                return walker.VariableDeclarators.TrySingle(
                            x => x is { Initializer.Value: { } value } &&
                                                  semanticModel.TryGetSymbol(value, cancellationToken, out var symbol) &&
                                                  SymbolComparer.Equal(symbol, assignedSymbol),
                            out var match) &&
                        match.Initializer?.Value.IsExecutedBefore(location) == ExecutedBefore.Yes &&
                        semanticModel.TryGetSymbol(match, cancellationToken, out ILocalSymbol? result)
                            ? result
                            : null;
            }

            return null;
        }
    }

    // x = x ?? Create() or x ?? (x = Create()): the assignment runs only when the member is null.
    internal static bool IsLazyCoalesce(AssignmentExpressionSyntax assignment, ExpressionSyntax left, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        return IsMember(CoalescedInRight()) ||
               IsMember(CoalescedBefore());

        ExpressionSyntax? CoalescedInRight()
        {
            return Unparenthesized(assignment.Right) is BinaryExpressionSyntax { RawKind: (int)SyntaxKind.CoalesceExpression, Left: { } coalesced }
                ? Unparenthesized(coalesced)
                : null;
        }

        ExpressionSyntax? CoalescedBefore()
        {
            var outer = OutermostParenthesized(assignment);
            return outer.Parent is BinaryExpressionSyntax { RawKind: (int)SyntaxKind.CoalesceExpression, Left: { } coalesced, Right: { } right } && right == outer ? Unparenthesized(coalesced) : null;
        }

        bool IsMember(ExpressionSyntax? member)
        {
            return member is not null &&
                   MemberPath.Equals(left, member) &&
                   semanticModel.TryGetSymbol(left, cancellationToken, out var assignedSymbol) &&
                   semanticModel.TryGetSymbol(member, cancellationToken, out var memberSymbol) &&
                   SymbolComparer.Equal(assignedSymbol, memberSymbol);
        }

        static SyntaxNode OutermostParenthesized(SyntaxNode node)
        {
            while (node.Parent is ParenthesizedExpressionSyntax parenthesized)
            {
                node = parenthesized;
            }

            return node;
        }
    }

    private static void Handle(SyntaxNodeAnalysisContext context)
    {
        if (!context.IsExcludedFromAnalysis() &&
            context.Node is AssignmentExpressionSyntax { Left: TupleExpressionSyntax tupleExpression } deconstruction)
        {
            HandleDeconstruction(tupleExpression, deconstruction.Right, deconstruction, context);
        }
        else if (!context.IsExcludedFromAnalysis() &&
                 context.Node is AssignmentExpressionSyntax { Left: DeclarationExpressionSyntax { Designation: ParenthesizedVariableDesignationSyntax designation }, Right: { } value })
        {
            HandleDesignation(designation, value, context);
        }
        else if (!context.IsExcludedFromAnalysis() &&
                 context.Node is AssignmentExpressionSyntax { Left: { } elementLeft } elementAssignment &&
                 Disposable.TryGetAssignedTupleElement(elementLeft, context.SemanticModel, context.CancellationToken, out var tuple, out var position))
        {
            if (IsTupleElementReassignedWithCreated(elementAssignment, tuple, position, context))
            {
                context.ReportDiagnostic(Diagnostic.Create(Descriptors.IDISP003DisposeBeforeReassigning, elementAssignment.GetLocation()));
            }
        }
        else if (!context.IsExcludedFromAnalysis() &&
            context.Node is AssignmentExpressionSyntax { Left: { } left, Right: { } right } assignment &&
            !left.IsKind(SyntaxKind.ElementAccessExpression) &&
            context.SemanticModel.TryGetSymbol(left, context.CancellationToken, out var assignedSymbol))
        {
            HandleCreated(assignment, right, assignedSymbol, context);

            if (IsReassignedWithCreated(assignment, context))
            {
                context.ReportDiagnostic(Diagnostic.Create(Descriptors.IDISP003DisposeBeforeReassigning, assignment.GetLocation()));
            }

            if (assignedSymbol is IParameterSymbol { RefKind: RefKind.Ref } refParameter &&
                refParameter.ContainingSymbol.DeclaredAccessibility != Accessibility.Private &&
                context.SemanticModel.TryGetType(right, context.CancellationToken, out var type) &&
                Disposable.IsAssignableFrom(type, context.Compilation))
            {
                context.ReportDiagnostic(Diagnostic.Create(Descriptors.IDISP008DoNotMixInjectedAndCreatedForMember, context.Node.GetLocation()));
            }
        }
    }

    // No previous value is lost: x ??= value assigns only when x is null.
    private static void HandleCoalesce(SyntaxNodeAnalysisContext context)
    {
        if (!context.IsExcludedFromAnalysis() &&
            context.Node is AssignmentExpressionSyntax { Left: { } left, Right: { } right } assignment &&
            context.SemanticModel.TryGetSymbol(left, context.CancellationToken, out var assignedSymbol))
        {
            HandleCreated(assignment, right, assignedSymbol, context);
        }
    }

    private static void HandleCreated(AssignmentExpressionSyntax assignment, ExpressionSyntax right, ISymbol assignedSymbol, SyntaxNodeAnalysisContext context)
    {
        if (LocalOrParameter.TryCreate(assignedSymbol, out var localOrParameter) &&
            Disposable.IsCreation(right, context.SemanticModel, context.CancellationToken) &&
            Disposable.ShouldDispose(localOrParameter, assignment, context.SemanticModel, context.CancellationToken) &&
            !Disposable.IsHandledByOtherLocal(right, assignedSymbol, context.SemanticModel, context.CancellationToken))
        {
            context.ReportDiagnostic(Diagnostic.Create(Descriptors.IDISP001DisposeCreated, assignment.GetLocation()));
        }
    }

    private static void HandleDeconstruction(TupleExpressionSyntax tuple, ExpressionSyntax? value, AssignmentExpressionSyntax assignment, SyntaxNodeAnalysisContext context)
    {
        var createdPositions = CreatedElementPositions(value, context);
        for (var i = 0; i < tuple.Arguments.Count; i++)
        {
            var elementValue = ElementValue(value, i, tuple.Arguments.Count);
            var isCreatedElement = createdPositions.Contains(i);
            switch (tuple.Arguments[i].Expression)
            {
                case TupleExpressionSyntax nested:
                    HandleDeconstruction(nested, elementValue, assignment, context);
                    break;
                case DeclarationExpressionSyntax { Designation: ParenthesizedVariableDesignationSyntax designation }:
                    HandleDesignation(designation, elementValue, context);
                    break;
                case DeclarationExpressionSyntax { Designation: SingleVariableDesignationSyntax designation } declaration:
                    HandleCreatedLocal(designation, elementValue, isCreatedElement, declaration, context);
                    break;
                case { } element
                    when !element.IsKind(SyntaxKind.ElementAccessExpression):
                    if (IsCreatedElement(elementValue, isCreatedElement, context) &&
                        context.SemanticModel.TryGetSymbol(element, context.CancellationToken, out var assignedSymbol) &&
                        LocalOrParameter.TryCreate(assignedSymbol, out var localOrParameter) &&
                        Disposable.ShouldDispose(localOrParameter, assignment, context.SemanticModel, context.CancellationToken) &&
                        !(elementValue is not null && Disposable.IsHandledByOtherLocal(elementValue, assignedSymbol, context.SemanticModel, context.CancellationToken)))
                    {
                        context.ReportDiagnostic(Diagnostic.Create(Descriptors.IDISP001DisposeCreated, element.GetLocation()));
                    }

                    if (IsReassignedWithCreated(assignment, element, context))
                    {
                        context.ReportDiagnostic(Diagnostic.Create(Descriptors.IDISP003DisposeBeforeReassigning, element.GetLocation()));
                    }

                    break;
            }
        }
    }

    private static void HandleDesignation(ParenthesizedVariableDesignationSyntax designation, ExpressionSyntax? value, SyntaxNodeAnalysisContext context)
    {
        var createdPositions = CreatedElementPositions(value, context);
        for (var i = 0; i < designation.Variables.Count; i++)
        {
            var elementValue = ElementValue(value, i, designation.Variables.Count);
            switch (designation.Variables[i])
            {
                case ParenthesizedVariableDesignationSyntax nested:
                    HandleDesignation(nested, elementValue, context);
                    break;
                case SingleVariableDesignationSyntax single:
                    HandleCreatedLocal(single, elementValue, createdPositions.Contains(i), single, context);
                    break;
            }
        }
    }

    private static void HandleCreatedLocal(SingleVariableDesignationSyntax designation, ExpressionSyntax? value, bool isCreatedElement, SyntaxNode location, SyntaxNodeAnalysisContext context)
    {
        if (IsCreatedElement(value, isCreatedElement, context) &&
            context.SemanticModel.GetDeclaredSymbol(designation, context.CancellationToken) is ILocalSymbol local &&
            Disposable.ShouldDispose(new LocalOrParameter(local), creation: null, context.SemanticModel, context.CancellationToken) &&
            !(value is not null && Disposable.IsHandledByOtherLocal(value, local, context.SemanticModel, context.CancellationToken)))
        {
            context.ReportDiagnostic(Diagnostic.Create(Descriptors.IDISP001DisposeCreated, location.GetLocation()));
        }
    }

    // The element of a tuple literal is checked itself, the elements of another tuple, such as one returned by a method, by their position.
    private static bool IsCreatedElement(ExpressionSyntax? elementValue, bool isCreatedElement, SyntaxNodeAnalysisContext context)
    {
        return elementValue is not null
            ? Disposable.IsCreation(elementValue, context.SemanticModel, context.CancellationToken)
            : isCreatedElement;
    }

    // The positions created by a deconstructed value that is not a tuple literal: Tuple.Create(...), new Tuple<...>(...), or a method, a property or an awaited task returning a tuple.
    private static List<int> CreatedElementPositions(ExpressionSyntax? value, SyntaxNodeAnalysisContext context)
    {
        return value is null or TupleExpressionSyntax
            ? new List<int>()
            : Disposable.CreatedElementPositions(value, context.SemanticModel, context.CancellationToken);
    }

    private static ExpressionSyntax? ElementValue(ExpressionSyntax? value, int index, int count)
    {
        return value is TupleExpressionSyntax { Arguments: { } arguments } && arguments.Count == count
            ? arguments[index].Expression
            : null;
    }

    private static bool IsReassignedWithCreated(AssignmentExpressionSyntax assignment, SyntaxNodeAnalysisContext context)
    {
        return IsReassignedWithCreated(assignment, assignment.Left, context);
    }

    private static bool IsReassignedWithCreated(AssignmentExpressionSyntax assignment, ExpressionSyntax left, SyntaxNodeAnalysisContext context)
    {
        // The caller of the setter disposes the previous value, unless the setter acquires ownership of the value.
        if (assignment.Right is IdentifierNameSyntax { Identifier.ValueText: "value" } &&
            assignment.FirstAncestor<AccessorDeclarationSyntax>() is { } accessor &&
            accessor.IsKind(SyntaxKind.SetAccessorDeclaration) &&
            !(context.SemanticModel.GetSymbolSafe(assignment.Right, context.CancellationToken) is IParameterSymbol value &&
              OwnershipTransfer.IsTransferred(value, context.Compilation)))
        {
            return false;
        }

        if (assignment.Parent is UsingStatementSyntax)
        {
            return false;
        }

        if (IsLazyCoalesce(assignment, left, context.SemanticModel, context.CancellationToken))
        {
            return false;
        }

        if (Disposable.IsAlreadyAssignedWithCreated(left, context.SemanticModel, context.CancellationToken, out var assignedSymbol))
        {
            switch (assignedSymbol)
            {
                case IPropertySymbol { ContainingType.MetadataName: "SerialDisposable`1", MetadataName: "Disposable" }:
                case IPropertySymbol { ContainingType.MetadataName: "SerialDisposable", MetadataName: "Disposable" }:
                case IPropertySymbol { ContainingType.MetadataName: "SingleAssignmentDisposable", MetadataName: "Disposable" }:
                case IDiscardSymbol:
                    return false;
            }

            return !IsPreviousValueHandled(assignedSymbol, left, assignment, context.SemanticModel, context.CancellationToken);
        }

        return false;
    }

    private static bool IsTupleElementReassignedWithCreated(AssignmentExpressionSyntax assignment, ExpressionSyntax tuple, int position, SyntaxNodeAnalysisContext context)
    {
        return assignment.Parent is not UsingStatementSyntax &&
               Disposable.IsCreation(assignment.Right, context.SemanticModel, context.CancellationToken) &&
               !IsLazyCoalesce(assignment, assignment.Left, context.SemanticModel, context.CancellationToken) &&
               Disposable.IsTupleElementAssignedWithCreated(tuple, position, assignment, context.SemanticModel, context.CancellationToken) &&
               !Disposable.IsTupleElementDisposedBefore(tuple, position, assignment, context.SemanticModel, context.CancellationToken) &&
               !Disposable.IsTupleElementAssignedInInitializeAndDisposed(tuple, position, assignment, context.SemanticModel, context.CancellationToken);
    }

    private static ExpressionSyntax Unparenthesized(ExpressionSyntax expression)
    {
        while (expression is ParenthesizedExpressionSyntax { Expression: { } inner })
        {
            expression = inner;
        }

        return expression;
    }

    private static bool IsNullChecked(ISymbol symbol, ExpressionSyntax assigned, SyntaxNode context, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        return (context.TryFirstAncestor(out IfStatementSyntax? ifStatement) &&
                ifStatement.Statement.Contains(context) &&
                IsNullCheck(ifStatement.Condition) &&
                !IsAssignedBefore(ifStatement)) ||
               IsAfterNotNullGuard() ||
               (!IsMemberOfAnotherInstance() &&
                (IsKeptWhenNotNull() || IsInBranchWhereNull()));

        // The null checks are those of the member of this instance.
        bool IsMemberOfAnotherInstance()
        {
            return !symbol.IsStatic &&
                   assigned is MemberAccessExpressionSyntax { Expression: not InstanceExpressionSyntax };
        }

        // x = x is null ? Create() : x
        bool IsKeptWhenNotNull()
        {
            return context is AssignmentExpressionSyntax { Right: { } right } assignment &&
                   assignment.Left == assigned &&
                   Unparenthesized(right) is ConditionalExpressionSyntax { Condition: { } condition, WhenTrue: { } whenTrue, WhenFalse: { } whenFalse } &&
                   ((IsSymbol(Unparenthesized(whenFalse)) && IsNullCheck(condition)) ||
                    (IsSymbol(Unparenthesized(whenTrue)) && IsNotNullCheck(condition)));
        }

        // A condition of an enclosing statement or conditional expression says that the symbol is null, and the symbol does not get a value between the condition and the assignment.
        bool IsInBranchWhereNull()
        {
            foreach (var ancestor in context.Ancestors())
            {
                switch (ancestor)
                {
                    case IfStatementSyntax candidate
                        when IsNullIn(candidate.Condition, candidate.Statement, candidate.Else):
                        return !IsGivenValueIn(candidate);
                    case ConditionalExpressionSyntax conditional
                        when IsNullIn(conditional.Condition, conditional.WhenTrue, conditional.WhenFalse):
                        return !IsGivenValueIn(conditional);
                    case WhileStatementSyntax loop:
                        return IsNullIn(loop.Condition, loop.Statement, null) &&
                               !IsGivenValueIn(loop);
                    case ForStatementSyntax { Condition: { } condition } loop:
                        return IsNullIn(condition, loop.Statement, null) &&
                               !IsGivenValueIn(loop.Statement);
                    case DoStatementSyntax loop
                        when IsNullIn(loop.Condition, loop.Statement, null):
                        // The symbol is null each time the loop is repeated, it must also be null before the loop.
                        if (IsLocalWithoutValueBefore(loop))
                        {
                            return !IsGivenValueIn(loop);
                        }

                        break;
                    case DoStatementSyntax:
                    case ForStatementSyntax:
                    case CommonForEachStatementSyntax:
                    case AnonymousFunctionExpressionSyntax:
                    case LocalFunctionStatementSyntax:
                    case MemberDeclarationSyntax:
                        return false;
                }
            }

            return false;
        }

        bool IsNullIn(ExpressionSyntax condition, SyntaxNode whenTrue, SyntaxNode? whenFalse)
        {
            return (IsAround(whenTrue) && IsNullCheck(condition)) ||
                   (whenFalse is { } && IsAround(whenFalse) && IsNotNullCheck(condition));
        }

        // Like node.Contains(context), without the time it takes to visit the ancestors of a deep node.
        bool IsAround(SyntaxNode node)
        {
            return node.Span.Contains(context.Span);
        }

        bool IsLocalWithoutValueBefore(DoStatementSyntax loop)
        {
            if (symbol is not ILocalSymbol ||
                !symbol.TrySingleDeclaration(cancellationToken, out VariableDeclaratorSyntax? declarator) ||
                declarator is not { Parent.Parent: LocalDeclarationStatementSyntax { Parent: { } parent } } ||
                (declarator.Initializer is { } initializer && !NullValue.Is(initializer.Value)))
            {
                return false;
            }

            var scope = parent is GlobalStatementSyntax { Parent: { } compilationUnit } ? compilationUnit : parent;
            foreach (var ancestor in loop.Ancestors())
            {
                if (ancestor == scope)
                {
                    return !IsGivenValueIn(scope);
                }

                if (ancestor is WhileStatementSyntax or DoStatementSyntax or ForStatementSyntax or CommonForEachStatementSyntax or AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax)
                {
                    return false;
                }
            }

            return false;
        }

        // Finds the assignments and the ref and out arguments before the context, when the context can run after them.
        bool IsGivenValueIn(SyntaxNode scope)
        {
            foreach (var node in scope.DescendantNodes(x => x.SpanStart < context.SpanStart))
            {
                if (node.SpanStart < context.SpanStart &&
                    IsGivenValueBy(node) &&
                    Branch.CanRunAfter(context, node))
                {
                    return true;
                }

                if (node is InvocationExpressionSyntax invocation &&
                    !IsAround(invocation) &&
                    Branch.CanRunAfter(context, invocation) &&
                    IsGivenCreatedValueInCall(invocation))
                {
                    return true;
                }
            }

            return false;

            // A method of the type, or one that it calls, can assign the member.
            bool IsGivenCreatedValueInCall(InvocationExpressionSyntax invocation)
            {
                if (symbol is not (IFieldSymbol or IPropertySymbol))
                {
                    return false;
                }

                using var walker = AssignmentExecutionWalker.For(symbol, invocation, symbol.IsStatic ? SearchScope.Type : SearchScope.Instance, semanticModel, cancellationToken);
                return walker.Assignments.Any(x => !invocation.Contains(x) &&
                                                   Disposable.IsCreation(x.Right, semanticModel, cancellationToken));
            }

            bool IsGivenValueBy(SyntaxNode node)
            {
                return node switch
                {
                    AssignmentExpressionSyntax { Left: TupleExpressionSyntax tuple } => tuple.DescendantNodes().OfType<ArgumentSyntax>().Any(x => IsSymbol(x.Expression)),
                    AssignmentExpressionSyntax assignment => IsSymbol(assignment.Left) && !NullValue.Is(assignment.Right),
                    ArgumentSyntax argument => !argument.RefKindKeyword.IsKind(SyntaxKind.None) &&
                                               !argument.RefKindKeyword.IsKind(SyntaxKind.InKeyword) &&
                                               IsSymbol(argument.Expression),
                    _ => false,
                };
            }
        }

        bool IsAfterNotNullGuard()
        {
            foreach (var ancestor in context.Ancestors())
            {
                switch (ancestor)
                {
                    case BlockSyntax block:
                        foreach (var statement in block.Statements)
                        {
                            if (statement.Contains(context))
                            {
                                break;
                            }

                            if (statement is IfStatementSyntax { Else: null } guard &&
                                Branch.IsExit(guard.Statement) &&
                                IsNotNullCheck(guard.Condition) &&
                                !IsAssignedAfter(guard, block))
                            {
                                return true;
                            }
                        }

                        break;
                    case WhileStatementSyntax:
                    case DoStatementSyntax:
                    case ForStatementSyntax:
                    case CommonForEachStatementSyntax:
                    case AnonymousFunctionExpressionSyntax:
                    case LocalFunctionStatementSyntax:
                    case MemberDeclarationSyntax:
                        return false;
                }
            }

            return false;
        }

        // True when the symbol is null if the condition is false.
        bool IsNotNullCheck(ExpressionSyntax candidate)
        {
            switch (candidate)
            {
                case ParenthesizedExpressionSyntax parenthesized:
                    return IsNotNullCheck(parenthesized.Expression);
                case PrefixUnaryExpressionSyntax negation
                    when negation.IsKind(SyntaxKind.LogicalNotExpression):
                    return IsNullCheck(negation.Operand);
                case IsPatternExpressionSyntax { Pattern: UnaryPatternSyntax { Pattern: ConstantPatternSyntax constantPattern } unaryPattern } isPattern
                    when unaryPattern.OperatorToken.IsKind(SyntaxKind.NotKeyword):
                    return IsSymbol(isPattern.Expression) &&
                           constantPattern.Expression.IsKind(SyntaxKind.NullLiteralExpression);
                case IsPatternExpressionSyntax { Pattern: RecursivePatternSyntax { Type: null, PositionalPatternClause: null, PropertyPatternClause.Subpatterns.Count: 0 } } isPattern:
                    return IsSymbol(isPattern.Expression);
                case BinaryExpressionSyntax binary
                    when binary.IsKind(SyntaxKind.NotEqualsExpression):
                    return (binary.Left.IsKind(SyntaxKind.NullLiteralExpression) && IsSymbol(binary.Right)) ||
                           (IsSymbol(binary.Left) && binary.Right.IsKind(SyntaxKind.NullLiteralExpression));
                case BinaryExpressionSyntax binary
                    when binary.IsKind(SyntaxKind.LogicalOrExpression):
                    return IsNotNullCheck(binary.Left) || IsNotNullCheck(binary.Right);
                default:
                    return NullValue.IsObjectCheck(candidate, out var value, out var isNotNull) &&
                           isNotNull &&
                           IsSymbol(value);
            }
        }

        bool IsAssignedAfter(IfStatementSyntax guard, BlockSyntax block)
        {
            using var walker = AssignmentExecutionWalker.Borrow(block, SearchScope.Member, semanticModel, cancellationToken);
            foreach (var assignment in walker.Assignments)
            {
                if (IsSymbol(assignment.Left) &&
                    assignment.SpanStart > guard.Span.End &&
                    assignment.SpanStart < context.SpanStart &&
                    Branch.CanRunAfter(context, assignment))
                {
                    return true;
                }
            }

            return false;
        }

        // True when the symbol is null if the condition is true.
        bool IsNullCheck(ExpressionSyntax candidate)
        {
            switch (candidate)
            {
                case ParenthesizedExpressionSyntax parenthesized:
                    return IsNullCheck(parenthesized.Expression);
                case PrefixUnaryExpressionSyntax negation
                    when negation.IsKind(SyntaxKind.LogicalNotExpression):
                    return IsNotNullCheck(negation.Operand);
                case IsPatternExpressionSyntax
                    when NullValue.IsObjectCheck(candidate, out var value, out var isNotNull):
                    return !isNotNull && IsSymbol(value);
                case IsPatternExpressionSyntax { Pattern: UnaryPatternSyntax { Pattern: RecursivePatternSyntax { Type: null, PositionalPatternClause: null, PropertyPatternClause.Subpatterns.Count: 0 } } unaryPattern } isPattern
                    when unaryPattern.OperatorToken.IsKind(SyntaxKind.NotKeyword):
                    return IsSymbol(isPattern.Expression);
                case IsPatternExpressionSyntax isPattern:
                    if (IsSymbol(isPattern.Expression) &&
                        isPattern.Pattern is ConstantPatternSyntax constantPattern &&
                        constantPattern.Expression.IsKind(SyntaxKind.NullLiteralExpression))
                    {
                        return true;
                    }

                    break;

                case BinaryExpressionSyntax binary
                    when binary.IsKind(SyntaxKind.EqualsExpression):
                    if (binary.Left.IsKind(SyntaxKind.NullLiteralExpression) &&
                        IsSymbol(binary.Right))
                    {
                        return true;
                    }

                    if (IsSymbol(binary.Left) &&
                        binary.Right.IsKind(SyntaxKind.NullLiteralExpression))
                    {
                        return true;
                    }

                    break;
                case BinaryExpressionSyntax binary when binary.IsKind(SyntaxKind.LogicalAndExpression):
                    return IsNullCheck(binary.Left) || IsNullCheck(binary.Right);
                case InvocationExpressionSyntax invocation:
                    if (invocation.Expression is IdentifierNameSyntax identifierName &&
                        invocation.ArgumentList.Arguments.Count == 2 &&
                        (identifierName.Identifier.ValueText == nameof(ReferenceEquals) ||
                         identifierName.Identifier.ValueText == nameof(Equals)))
                    {
                        if (invocation.ArgumentList.Arguments.TrySingle(x => x.Expression.IsKind(SyntaxKind.NullLiteralExpression), out _) &&
                            invocation.ArgumentList.Arguments.TrySingle(x => IsSymbol(x.Expression), out _))
                        {
                            return true;
                        }
                    }
                    else if (invocation.Expression is MemberAccessExpressionSyntax { Name: IdentifierNameSyntax memberIdentifier } &&
                             invocation.ArgumentList.Arguments.Count == 2 &&
                             (memberIdentifier.Identifier.ValueText == nameof(ReferenceEquals) ||
                              memberIdentifier.Identifier.ValueText == nameof(Equals)))
                    {
                        if (invocation.ArgumentList.Arguments.TrySingle(x => x.Expression.IsKind(SyntaxKind.NullLiteralExpression), out _) &&
                            invocation.ArgumentList.Arguments.TrySingle(x => IsSymbol(x.Expression), out _))
                        {
                            return true;
                        }
                    }

                    break;
            }

            return false;
        }

        bool IsSymbol(ExpressionSyntax expression)
        {
            if (expression is IdentifierNameSyntax identifierName)
            {
                return identifierName.Identifier.ValueText == symbol.Name &&
                       semanticModel.TryGetSymbol(identifierName, cancellationToken, out var candidate) &&
                       SymbolComparer.Equal(candidate, symbol);
            }

            if (symbol.IsEitherKind(SymbolKind.Field, SymbolKind.Property) &&
                expression is MemberAccessExpressionSyntax { Expression: InstanceExpressionSyntax _, Name: IdentifierNameSyntax identifier })
            {
                return identifier.Identifier.ValueText == symbol.Name;
            }

            return false;
        }

        bool IsAssignedBefore(IfStatementSyntax nullCheck)
        {
            using var walker = AssignmentExecutionWalker.Borrow(nullCheck, SearchScope.Member, semanticModel, cancellationToken);
            foreach (var assignment in walker.Assignments)
            {
                if (IsSymbol(assignment.Left) &&
                    assignment.SpanStart < context.SpanStart)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
