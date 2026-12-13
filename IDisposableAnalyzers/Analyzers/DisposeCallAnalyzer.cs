namespace IDisposableAnalyzers;

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Threading;

using Gu.Roslyn.AnalyzerExtensions;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
internal class DisposeCallAnalyzer : DiagnosticAnalyzer
{
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = ImmutableArray.Create(
        Descriptors.IDISP007DoNotDisposeInjected,
        Descriptors.IDISP016DoNotUseDisposedInstance,
        Descriptors.IDISP017PreferUsing);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(start =>
        {
            OwnershipTransfer.Register(start.Compilation, start.Options, start.CancellationToken);
            start.RegisterSyntaxNodeAction(c => Handle(c), SyntaxKind.InvocationExpression);
        });
    }

    private static void Handle(SyntaxNodeAnalysisContext context)
    {
        if (!context.IsExcludedFromAnalysis() &&
            context.Node is InvocationExpressionSyntax { ArgumentList.Arguments.Count: 0 } invocation &&
            //// The name is checked first: getting a type in the initializer of a large table binds the whole initializer again.
            invocation.TryGetMethodName(out var name) &&
            name is "Dispose" or "DisposeAsync" &&
            context.SemanticModel.GetTypeInfo(invocation.Expression, context.CancellationToken).Type is not IFunctionPointerTypeSymbol &&
            DisposeCall.MatchAny(invocation, context.SemanticModel, context.CancellationToken) is { } call &&
            !invocation.TryFirstAncestorOrSelf<AnonymousFunctionExpressionSyntax>(out _) &&
            call.FindDisposed(context.SemanticModel, context.CancellationToken) is { } disposed)
        {
            if (Disposable.IsCachedOrInjectedOnly(disposed, invocation, context.SemanticModel, context.CancellationToken) &&
                !StaticMemberInStaticContext(disposed, context) &&
                NotLeaveOpen())
            {
                context.ReportDiagnostic(Diagnostic.Create(Descriptors.IDISP007DoNotDisposeInjected, invocation.FirstAncestorOrSelf<StatementSyntax>()?.GetLocation() ?? invocation.GetLocation()));
            }

            var isLocalMemberAccess = invocation.Expression is MemberAccessExpressionSyntax { Expression: IdentifierNameSyntax _ };
            var isLocalConditionalAccess = invocation.Expression is MemberBindingExpressionSyntax &&
                                           invocation.Parent is ConditionalAccessExpressionSyntax { Expression: IdentifierNameSyntax _ };
            if ((isLocalMemberAccess || isLocalConditionalAccess) &&
                context.SemanticModel.TryGetSymbol(disposed, context.CancellationToken, out ILocalSymbol? local))
            {
                if (IsUsedAfter(local, -1, invocation, context, out var locations))
                {
                    context.ReportDiagnostic(Diagnostic.Create(Descriptors.IDISP016DoNotUseDisposedInstance, invocation.FirstAncestorOrSelf<StatementSyntax>()?.GetLocation() ?? invocation.GetLocation(), additionalLocations: locations));
                }

                // local?.Dispose() is kept for a local that may be null, a using is not suggested for it.
                if (isLocalMemberAccess &&
                    IsPreferUsing(local, invocation, context))
                {
                    context.ReportDiagnostic(Diagnostic.Create(Descriptors.IDISP017PreferUsing, invocation.GetLocation()));
                }
            }
            else if ((isLocalMemberAccess || isLocalConditionalAccess) &&
                     context.SemanticModel.TryGetSymbol(disposed, context.CancellationToken, out IParameterSymbol? parameter))
            {
                // Like a local that was assigned a created value. The caller decides how long the instance passed to another parameter can be used.
                if (OwnershipTransfer.IsTransferred(parameter, invocation, context.SemanticModel, context.CancellationToken) &&
                    IsUsedAfter(parameter, -1, invocation, context, out var parameterLocations))
                {
                    context.ReportDiagnostic(Diagnostic.Create(Descriptors.IDISP016DoNotUseDisposedInstance, invocation.FirstAncestorOrSelf<StatementSyntax>()?.GetLocation() ?? invocation.GetLocation(), additionalLocations: parameterLocations));
                }
            }
            else if (TupleElementOfLocal(invocation, context, out var tupleLocal, out var position) &&
                     IsUsedAfter(tupleLocal, position, invocation, context, out var elementLocations))
            {
                context.ReportDiagnostic(Diagnostic.Create(Descriptors.IDISP016DoNotUseDisposedInstance, invocation.FirstAncestorOrSelf<StatementSyntax>()?.GetLocation() ?? invocation.GetLocation(), additionalLocations: elementLocations));
            }

            bool StaticMemberInStaticContext(ExpressionSyntax disposed, SyntaxNodeAnalysisContext context)
            {
                return context.ContainingSymbol is { IsStatic: true } &&
                       context.SemanticModel.GetSymbolSafe(disposed, context.CancellationToken) is { } symbol &&
                       FieldOrProperty.TryCreate(symbol, out var fieldOrProperty) &&
                       fieldOrProperty.IsStatic;
            }

            bool NotLeaveOpen()
            {
                if (invocation.FirstAncestor<IfStatementSyntax>() is { Condition: { } condition } ifStatement)
                {
                    return condition switch
                    {
                        PrefixUnaryExpressionSyntax { OperatorToken.RawKind: (int)SyntaxKind.ExclamationToken, Operand: { } operand }
                            when Field(operand)?.EndsWith("leaveOpen", StringComparison.OrdinalIgnoreCase) is true &&
                                 ifStatement.Statement.Contains(invocation)
                            => false,
                        _ => true,
                    };

                    static string? Field(ExpressionSyntax candidate)
                    {
                        return candidate switch
                        {
                            IdentifierNameSyntax identifierName => identifierName.Identifier.ValueText,
                            MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax, Name: IdentifierNameSyntax { } identifierName } => identifierName.Identifier.ValueText,
                            _ => null,
                        };
                    }
                }

                return true;
            }
        }
    }

    // With a position, the uses are those of the element of the tuple local at this position, otherwise those of the local or parameter.
    private static bool IsUsedAfter(ISymbol localOrParameter, int position, InvocationExpressionSyntax invocation, SyntaxNodeAnalysisContext context, [NotNullWhen(true)] out IReadOnlyList<Location>? locations)
    {
        List<ExpressionSyntax>? allReassignments = null;
        List<ExpressionSyntax>? reassignments = null;
        if (Scope(localOrParameter, invocation, context.CancellationToken) is { } block)
        {
            // A local function runs where it is called, not where it is declared, so only uses inside it are known to follow the dispose.
            if (invocation.FirstAncestor<LocalFunctionStatementSyntax>() is { } localFunction &&
                !localFunction.Contains(block))
            {
                block = localFunction;
            }

            List<Location>? temp = null;
            using var walker = IdentifierNameWalker.Borrow(block);
            foreach (var identifierName in walker.IdentifierNames)
            {
                if (identifierName.Identifier.ValueText == localOrParameter.Name &&
                    context.SemanticModel.TryGetSymbol(identifierName, context.CancellationToken, out ISymbol? candidate) &&
                    SymbolComparer.Equal(localOrParameter, candidate) &&
                    Use(identifierName) is { } use &&
                    !IsAssigned(use) &&
                    !IsInNameof(identifierName) &&
                    !IsCleanupInCatch(use) &&
                    IsExecutedAfterInvocation(use, block, null))
                {
                    temp ??= new List<Location>();
                    temp.Add(use.GetLocation());
                }
            }

            locations = temp;
            return locations != null;
        }

        locations = null;
        return false;

        // The local or parameter itself, or the element at the position when the identifier reads it.
        ExpressionSyntax? Use(IdentifierNameSyntax identifierName)
        {
            if (position < 0)
            {
                return identifierName;
            }

            if (Disposable.TryGetElement(identifierName, context.SemanticModel, context.CancellationToken, out var element, out var elementPosition) &&
                elementPosition == position)
            {
                return element;
            }

            return null;
        }

        // A use in a local function runs where the local function is called, not where it is declared.
        bool IsExecutedAfterInvocation(ExpressionSyntax location, SyntaxNode scope, HashSet<LocalFunctionStatementSyntax>? visited)
        {
            if (location.FirstAncestor<LocalFunctionStatementSyntax>() is { } localFunction &&
                scope.Contains(localFunction) &&
                !localFunction.Contains(invocation))
            {
                // A reassignment, or a call that reassigns, earlier in the local function runs before the use wherever the function is called.
                if (IsReassignedIn(localFunction, location, allReassignments ??= Reassignments(scope)))
                {
                    return false;
                }

                visited ??= new HashSet<LocalFunctionStatementSyntax>();
                if (!visited.Add(localFunction) ||
                    context.SemanticModel.GetDeclaredSymbol(localFunction, context.CancellationToken) is not { } localFunctionSymbol)
                {
                    return false;
                }

                // A call runs the local function there, and a method group converted to a delegate there can run it from then on.
                foreach (var reference in scope.DescendantNodes().OfType<SimpleNameSyntax>())
                {
                    if (reference.Identifier.ValueText == localFunctionSymbol.Name &&
                        !IsInNameof(reference) &&
                        SymbolEqualityComparer.Default.Equals(context.SemanticModel.GetSymbolInfo(reference, context.CancellationToken).Symbol?.OriginalDefinition, localFunctionSymbol) &&
                        IsExecutedAfterInvocation(reference, scope, visited))
                    {
                        return true;
                    }
                }

                return false;
            }

            return invocation.IsExecutedBefore(location) == ExecutedBefore.Yes &&
                   !(FindTryCaughtAt(location) is { } tryStatement && IsLastInTry(tryStatement, scope)) &&
                   !IsReassigned(location, reassignments ??= ReassignmentsAfterInvocation(scope));
        }

        // The try statement with the dispose in its block and the location in one of its catch clauses.
        TryStatementSyntax? FindTryCaughtAt(ExpressionSyntax location)
        {
            return location.Ancestors()
                           .OfType<CatchClauseSyntax>()
                           .Select(x => x.Parent)
                           .OfType<TryStatementSyntax>()
                           .FirstOrDefault(x => x.Block.Contains(invocation));
        }

        // A catch clause that disposes again, or checks for null to do it, is written for an exception thrown before the dispose, and disposing twice is harmless.
        bool IsCleanupInCatch(ExpressionSyntax use)
        {
            return FindTryCaughtAt(use) is not null &&
                   (IsComparedWithNull(use) || IsDisposed(use));

            static bool IsComparedWithNull(ExpressionSyntax use)
            {
                return use.Parent switch
                {
                    BinaryExpressionSyntax { RawKind: (int)SyntaxKind.EqualsExpression or (int)SyntaxKind.NotEqualsExpression } binary
                        => binary.Left.IsKind(SyntaxKind.NullLiteralExpression) || binary.Right.IsKind(SyntaxKind.NullLiteralExpression),
                    IsPatternExpressionSyntax { Pattern: ConstantPatternSyntax constant } => IsNull(constant),
                    IsPatternExpressionSyntax { Pattern: UnaryPatternSyntax { Pattern: ConstantPatternSyntax constant } } => IsNull(constant),
                    _ => false,
                };

                static bool IsNull(ConstantPatternSyntax pattern) => pattern.Expression.IsKind(SyntaxKind.NullLiteralExpression);
            }

            bool IsDisposed(ExpressionSyntax use)
            {
                var call = use.Parent switch
                {
                    MemberAccessExpressionSyntax { Parent: InvocationExpressionSyntax parent } memberAccess
                        when memberAccess.Expression == use
                        => parent,
                    ConditionalAccessExpressionSyntax { WhenNotNull: InvocationExpressionSyntax { Expression: MemberBindingExpressionSyntax } whenNotNull } conditionalAccess
                        when conditionalAccess.Expression == use
                        => whenNotNull,
                    _ => null,
                };

                return call is not null &&
                       DisposeCall.MatchAny(call, context.SemanticModel, context.CancellationToken) is not null;
            }
        }

        // When nothing that can throw runs between the dispose and the end of the try block, the exception that is caught was thrown before the dispose.
        bool IsLastInTry(TryStatementSyntax tryStatement, SyntaxNode scope)
        {
            if (invocation.FirstAncestor<StatementSyntax>() is not ExpressionStatementSyntax { Expression: InvocationExpressionSyntax or ConditionalAccessExpressionSyntax or AwaitExpressionSyntax } disposeStatement)
            {
                return false;
            }

            // The exception can also be thrown in the next iteration, when the loop does not declare a new instance.
            var isInLoop = tryStatement.Ancestors()
                                       .TakeWhile(x => x != scope)
                                       .Any(x => x is DoStatementSyntax or ForStatementSyntax or CommonForEachStatementSyntax or WhileStatementSyntax);
            for (SyntaxNode node = disposeStatement; node != tryStatement.Block && node.Parent is { } parent; node = parent)
            {
                switch (parent)
                {
                    case BlockSyntax block
                        when Next(block.Statements, node) is { } next:
                        return IsSimpleExit(next, isInLoop);
                    case SwitchSectionSyntax section
                        when Next(section.Statements, node) is { } next and not BreakStatementSyntax:
                        return IsSimpleExit(next, isInLoop);
                    case BlockSyntax or SwitchSectionSyntax or SwitchStatementSyntax or IfStatementSyntax or ElseClauseSyntax:
                        break;
                    default:
                        return false;
                }
            }

            return !isInLoop;

            static StatementSyntax? Next(SyntaxList<StatementSyntax> statements, SyntaxNode node)
            {
                return statements.SkipWhile(x => x != node).ElementAtOrDefault(1);
            }

            static bool IsSimpleExit(StatementSyntax statement, bool isInLoop)
            {
                return statement switch
                {
                    ReturnStatementSyntax { Expression: null or LiteralExpressionSyntax or DefaultExpressionSyntax or IdentifierNameSyntax } => true,
                    YieldStatementSyntax { Expression: null } => true,
                    ContinueStatementSyntax => !isInLoop,
                    _ => false,
                };
            }
        }

        static bool IsAssigned(ExpressionSyntax identifier)
        {
            if (DeconstructionAssignment(identifier) is not null)
            {
                return true;
            }

            return identifier.Parent switch
            {
                AssignmentExpressionSyntax { Left: { } left } => left == identifier,
                ArgumentSyntax { RefOrOutKeyword: { } keyword } => keyword.IsKind(SyntaxKind.OutKeyword),
                _ => false,
            };
        }

        // nameof(x) is a constant and does not read the instance.
        static bool IsInNameof(SimpleNameSyntax identifier)
        {
            foreach (var invocation in identifier.Ancestors().OfType<InvocationExpressionSyntax>())
            {
                if (invocation.IsNameOf())
                {
                    return true;
                }
            }

            return false;
        }

        // All the reassignments of the local or parameter, computed once for all its uses.
        // A call to a local function that reassigns the local counts as a reassignment where the call is.
        List<ExpressionSyntax> Reassignments(SyntaxNode scope)
        {
            var reassignments = new List<ExpressionSyntax>();
            HashSet<LocalFunctionStatementSyntax>? visited = null;
            using var walker = MutationWalker.For(localOrParameter, context.SemanticModel, context.CancellationToken);
            foreach (var mutation in walker.All())
            {
                if (mutation.TryFirstAncestorOrSelf(out ExpressionSyntax? expression))
                {
                    Add(expression);
                }
            }

            // MutationWalker only sees the assignment, not the local, when the local is a target of a deconstruction.
            foreach (var identifierName in scope.DescendantNodes().OfType<IdentifierNameSyntax>())
            {
                if (identifierName.Identifier.ValueText == localOrParameter.Name &&
                    DeconstructionAssignment(identifierName) is { } assignment &&
                    context.SemanticModel.TryGetSymbol(identifierName, context.CancellationToken, out ISymbol? candidate) &&
                    SymbolComparer.Equal(localOrParameter, candidate))
                {
                    Add(assignment);
                }

                // An assignment to the element replaces the disposed instance, like a reassignment of the local.
                if (position >= 0 &&
                    identifierName.Identifier.ValueText == localOrParameter.Name &&
                    Use(identifierName) is { } element &&
                    (IsAssigned(element) || element.Parent is ArgumentSyntax { RefKindKeyword.RawKind: (int)SyntaxKind.RefKeyword }) &&
                    context.SemanticModel.TryGetSymbol(identifierName, context.CancellationToken, out ISymbol? elementLocal) &&
                    SymbolComparer.Equal(localOrParameter, elementLocal))
                {
                    Add(DeconstructionAssignment(element) ?? element.Parent as AssignmentExpressionSyntax ?? element);
                }
            }

            return reassignments;

            void Add(ExpressionSyntax reassignment)
            {
                reassignments.Add(reassignment);
                if (reassignment.FirstAncestor<LocalFunctionStatementSyntax>() is { } localFunction &&
                    scope.Contains(localFunction) &&
                    !localFunction.Contains(invocation) &&
                    (visited ??= new HashSet<LocalFunctionStatementSyntax>()).Add(localFunction) &&
                    context.SemanticModel.GetDeclaredSymbol(localFunction, context.CancellationToken) is { } localFunctionSymbol)
                {
                    foreach (var call in scope.DescendantNodes().OfType<InvocationExpressionSyntax>())
                    {
                        if (call.Expression is IdentifierNameSyntax { Identifier.ValueText: { } name } &&
                            name == localFunctionSymbol.Name &&
                            SymbolEqualityComparer.Default.Equals(context.SemanticModel.GetSymbolInfo(call, context.CancellationToken).Symbol?.OriginalDefinition, localFunctionSymbol))
                        {
                            Add(call);
                        }
                    }
                }
            }
        }

        // The reassignments that may run after the dispose call, in source order, computed once for all the uses of the local.
        List<ExpressionSyntax> ReassignmentsAfterInvocation(SyntaxNode scope)
        {
            var reassignments = new List<ExpressionSyntax>();
            foreach (var reassignment in allReassignments ??= Reassignments(scope))
            {
                if (invocation.IsExecutedBefore(reassignment) != ExecutedBefore.No)
                {
                    reassignments.Add(reassignment);
                }
            }

            reassignments.Sort((x, y) => x.SpanStart.CompareTo(y.SpanStart));
            return reassignments;
        }

        // A reassignment, or a call to a local function that reassigns, directly in the local function and not in a nested function, that runs before the location.
        static bool IsReassignedIn(LocalFunctionStatementSyntax localFunction, ExpressionSyntax location, List<ExpressionSyntax> reassignments)
        {
            foreach (var reassignment in reassignments)
            {
                if (reassignment.FirstAncestor<LocalFunctionStatementSyntax>() == localFunction &&
                    reassignment.IsExecutedBefore(location) == ExecutedBefore.Yes)
                {
                    return true;
                }
            }

            return false;
        }

        static bool IsReassigned(ExpressionSyntax location, List<ExpressionSyntax> reassignments)
        {
            foreach (var reassignment in reassignments)
            {
                if (reassignment.IsExecutedBefore(location) != ExecutedBefore.No)
                {
                    return true;
                }
            }

            return false;
        }
    }

    private static bool IsPreferUsing(ILocalSymbol local, InvocationExpressionSyntax invocation, SyntaxNodeAnalysisContext context)
    {
        return (DisposeCall.MatchDispose(invocation, context.SemanticModel, context.CancellationToken) is { } ||
                DisposeCall.IsAwaitedDisposeAsyncStatement(invocation, context.SemanticModel, context.CancellationToken)) &&
               local.TrySingleDeclaration(context.CancellationToken, out var declaration) &&
               declaration is VariableDeclaratorSyntax declarator &&
               declaration.TryFirstAncestor(out LocalDeclarationStatementSyntax? localDeclarationStatement) &&
               !localDeclarationStatement.UsingKeyword.IsKind(SyntaxKind.UsingKeyword) &&
               invocation.TryFirstAncestor(out ExpressionStatementSyntax? expressionStatement) &&
               !IsMutated() &&
               (DeclarationIsAssignment() || IsTrivialTryFinally());

        bool DeclarationIsAssignment()
        {
            return AreSiblings(localDeclarationStatement!, expressionStatement!) &&
                   declarator is { Initializer.Value: { } value } &&
                   Disposable.IsCreation(value, context.SemanticModel, context.CancellationToken) &&
                   !Escapes();
        }

        // Top-level statements are siblings when they are in the same compilation unit, each in its own GlobalStatementSyntax.
        static bool AreSiblings(StatementSyntax statement, StatementSyntax other)
        {
            return statement.Parent == other.Parent ||
                   (statement.Parent is GlobalStatementSyntax { Parent: { } parent } &&
                    other.Parent is GlobalStatementSyntax { Parent: { } otherParent } &&
                    parent == otherParent);
        }

        bool Escapes()
        {
            var localOrParameter = new LocalOrParameter(local);
            return Disposable.Returns(localOrParameter, context.SemanticModel, context.CancellationToken) ||
                   Disposable.Assigns(localOrParameter, context.SemanticModel, context.CancellationToken, out _) ||
                   Disposable.Stores(localOrParameter, context.SemanticModel, context.CancellationToken, out _) ||
                   Disposable.IsGivenAwayInCondition(local, expressionStatement!, context.SemanticModel, context.CancellationToken);
        }

        bool IsTrivialTryFinally()
        {
            return expressionStatement!.Parent is BlockSyntax { Statements.Count: 1, Parent: FinallyClauseSyntax { Parent: TryStatementSyntax tryStatement } } &&
                   !tryStatement.Catches.Any();
        }

        bool IsMutated()
        {
            using var walker = MutationWalker.For(local, context.SemanticModel, context.CancellationToken);
            if (declarator.Initializer?.Value.IsKind(SyntaxKind.NullLiteralExpression) == true &&
                walker.TrySingle(out var mutation) &&
                mutation.TryFirstAncestor(out ExpressionStatementSyntax? statement) &&
                statement.Parent is BlockSyntax block &&
                block.Statements[0] == statement &&
                block.Parent is TryStatementSyntax)
            {
                return false;
            }

            return walker.All().Any() ||
                   IsDeconstructionTarget();
        }

        // MutationWalker only sees the assignment, not the local, when the local is a target of a deconstruction.
        bool IsDeconstructionTarget()
        {
            if (Scope(local, context.CancellationToken) is { } scope)
            {
                foreach (var identifierName in scope.DescendantNodes().OfType<IdentifierNameSyntax>())
                {
                    if (identifierName.Identifier.ValueText == local.Name &&
                        DeconstructionAssignment(identifierName) is not null &&
                        context.SemanticModel.TryGetSymbol(identifierName, context.CancellationToken, out ILocalSymbol? candidate) &&
                        LocalSymbolComparer.Equal(local, candidate))
                    {
                        return true;
                    }
                }
            }

            return false;
        }
    }

    private static SyntaxNode? Scope(ISymbol localOrParameter, InvocationExpressionSyntax invocation, CancellationToken cancellationToken)
    {
        return localOrParameter switch
        {
            ILocalSymbol local => Scope(local, cancellationToken),

            // A captured parameter of a primary constructor is like a field: its uses in the other members are not known to follow the dispose.
            IParameterSymbol { ContainingSymbol: IMethodSymbol { DeclaringSyntaxReferences: { Length: 1 } references } }
                when references[0].GetSyntax(cancellationToken) is TypeDeclarationSyntax
                => null,
            IParameterSymbol => (SyntaxNode?)invocation.FirstAncestor<AccessorDeclarationSyntax>() ?? invocation.FirstAncestor<MemberDeclarationSyntax>(),
            _ => null,
        };
    }

    private static SyntaxNode? Scope(ILocalSymbol local, CancellationToken cancellationToken)
    {
        if (local.TrySingleDeclaration(cancellationToken, out var declaration))
        {
            return declaration switch
            {
                ForEachStatementSyntax x => x.Statement,
                _ => declaration.FirstAncestorOrSelf<BlockSyntax>() ?? declaration.FirstAncestor<GlobalStatementSyntax>()?.Parent,
            };
        }

        return null;
    }

    // The tuple local and the position of the element disposed by pair.Item1.Dispose(), pair.Value.Item1?.Dispose() and the like.
    private static bool TupleElementOfLocal(InvocationExpressionSyntax invocation, SyntaxNodeAnalysisContext context, [NotNullWhen(true)] out ILocalSymbol? local, out int position)
    {
        var target = invocation switch
        {
            { Expression: MemberAccessExpressionSyntax { Expression: { } expression } } => expression,
            { Expression: MemberBindingExpressionSyntax _, Parent: ConditionalAccessExpressionSyntax { Expression: { } expression } } => expression,
            _ => null,
        };

        while (target is ParenthesizedExpressionSyntax { Expression: { } inner })
        {
            target = inner;
        }

        var root = target;
        while (true)
        {
            switch (root)
            {
                case MemberAccessExpressionSyntax { Expression: { } expression }:
                    root = expression;
                    break;
                case InvocationExpressionSyntax { Expression: { } expression }:
                    root = expression;
                    break;
                case ParenthesizedExpressionSyntax { Expression: { } expression }:
                    root = expression;
                    break;
                case PostfixUnaryExpressionSyntax { RawKind: (int)SyntaxKind.SuppressNullableWarningExpression, Operand: { } expression }:
                    root = expression;
                    break;
                case IdentifierNameSyntax identifierName
                    when Disposable.TryGetElement(identifierName, context.SemanticModel, context.CancellationToken, out var element, out position) &&
                         element == target &&
                         context.SemanticModel.TryGetSymbol(identifierName, context.CancellationToken, out local):
                    return true;
                default:
                    local = null;
                    position = -1;
                    return false;
            }
        }
    }

    // Returns the assignment when identifier is a target of a deconstruction like (x, y) = ...
    private static AssignmentExpressionSyntax? DeconstructionAssignment(ExpressionSyntax identifier)
    {
        ExpressionSyntax node = identifier;
        while (node.Parent is ArgumentSyntax { RefOrOutKeyword.RawKind: 0, Parent: TupleExpressionSyntax tuple })
        {
            if (tuple.Parent is AssignmentExpressionSyntax assignment &&
                assignment.Left == tuple)
            {
                return assignment;
            }

            node = tuple;
        }

        return null;
    }
}
