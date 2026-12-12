namespace IDisposableAnalyzers;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

using Gu.Roslyn.AnalyzerExtensions;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

internal static partial class Disposable
{
    // True when a usage returns, assigns, stores or gives away the value of the local or parameter, even in one branch only: a using statement would dispose it too early.
    // The holders are the symbol and the other locals that get the value, directly or in an object that keeps it. They can be declared outside the scope.
    internal static bool HandsOff(ISymbol localOrParameter, SyntaxNode scope, Func<SyntaxNode, bool> isIncluded, ISet<ISymbol> holders, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        using var recursion = Recursion.Borrow(localOrParameter.ContainingType, semanticModel, cancellationToken);
        return HolderHandsOff(localOrParameter);

        bool HolderHandsOff(ISymbol holder)
        {
            return holders.Add(holder) &&
                   scope.DescendantNodes()
                        .OfType<IdentifierNameSyntax>()
                        .Any(x => x.Identifier.ValueText == holder.Name &&
                                  isIncluded(x) &&
                                  SymbolEqualityComparer.Default.Equals(semanticModel.GetSymbolInfo(x, cancellationToken).Symbol, holder) &&
                                  (IsValueHandedOff(x) || IsCapturedAndHandedOff(x)));
        }

        // A lambda that is returned or assigned to a member uses the value later.
        bool IsCapturedAndHandedOff(IdentifierNameSyntax usage)
        {
            return usage.Ancestors()
                        .TakeWhile(x => x != scope)
                        .OfType<AnonymousFunctionExpressionSyntax>()
                        .Any(x => !DeclaresHolder(x) && IsValueHandedOff(x));
        }

        bool DeclaresHolder(SyntaxNode function) => holders.Any(x => x.DeclaringSyntaxReferences.Any(r => r.SyntaxTree == function.SyntaxTree && function.Span.Contains(r.Span)));

        bool IsValueHandedOff(ExpressionSyntax value)
        {
            while (true)
            {
                if (IsHandedOff(value, recursion))
                {
                    return true;
                }

                var outermost = Identity(value, Restart(recursion)) ?? value;
                if (AssignedLocal(outermost) is { } local &&
                    HolderHandsOff(local))
                {
                    return true;
                }

                if (DisposedByReturnValue(outermost, Restart(recursion), out var owner) &&
                    owner != outermost)
                {
                    // The method acquires ownership and does not return an instance that can be disposed here.
                    if (owner.Parent is ExpressionStatementSyntax ||
                        semanticModel.GetTypeInfo(owner, cancellationToken).Type is not { } type ||
                        !IsAssignableFrom(type, semanticModel.Compilation))
                    {
                        return true;
                    }

                    value = owner;
                }
                else if (Container(outermost) is { } container)
                {
                    value = container;
                }
                else
                {
                    return false;
                }
            }
        }

        ISymbol? AssignedLocal(ExpressionSyntax value)
        {
            return value.Parent switch
            {
                EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax declarator } => semanticModel.GetDeclaredSymbol(declarator, cancellationToken) as ILocalSymbol,
                AssignmentExpressionSyntax { Left: { } left, Right: { } right } when right == value => LocalOrParameterSymbol(left),
                IsPatternExpressionSyntax { Pattern: DeclarationPatternSyntax { Designation: SingleVariableDesignationSyntax designation } } => semanticModel.GetDeclaredSymbol(designation, cancellationToken),
                IsPatternExpressionSyntax { Pattern: RecursivePatternSyntax { Designation: SingleVariableDesignationSyntax designation } } => semanticModel.GetDeclaredSymbol(designation, cancellationToken),
                _ => null,
            };
        }

        ISymbol? LocalOrParameterSymbol(ExpressionSyntax expression) => semanticModel.GetSymbolInfo(expression, cancellationToken).Symbol is (ILocalSymbol or IParameterSymbol) and var symbol ? symbol : null;

        // An object or a collection that keeps the value without owning it.
        ExpressionSyntax? Container(ExpressionSyntax value)
        {
            return value.Parent switch
            {
                AssignmentExpressionSyntax parent => parent,
                ArgumentSyntax { Parent: TupleExpressionSyntax tuple } => tuple,
                ArgumentSyntax { Parent: ArgumentListSyntax { Parent: BaseObjectCreationExpressionSyntax creation } } argument when KeepsArgument(argument, creation) => creation,
                ArgumentSyntax argument when Restart(recursion).Target(argument) is { } target && AccessibleInReturnValue(target, recursion, out var result) => result,
                AnonymousObjectMemberDeclaratorSyntax { Parent: ExpressionSyntax creation } => creation,
                ExpressionElementSyntax { Parent: ExpressionSyntax collection } => collection,
                InitializerExpressionSyntax { Parent: ExpressionSyntax creation } => creation,
                _ => null,
            };
        }

        bool KeepsArgument(ArgumentSyntax argument, BaseObjectCreationExpressionSyntax creation)
        {
            if (Restart(recursion).Target(argument) is { Declaration: { } } target)
            {
                return Assigns(target, recursion, out _) ||
                       Stores(target, Restart(recursion), out _);
            }

            // A type of a library is assumed to keep its arguments when its instances must be disposed, such as a StreamReader that leaves the stream open.
            return semanticModel.GetTypeInfo(creation, cancellationToken).Type is { } type &&
                   IsAssignableFrom(type, semanticModel.Compilation);
        }
    }

    // The usage itself gives the value away, the rest of the method is not looked at.
    private static bool IsHandedOff(ExpressionSyntax usage, Recursion recursion)
    {
        return Returns(usage, Restart(recursion)) ||
               Assigns(usage, Restart(recursion), out _) ||
               AssignsOutOrRefParameter(usage, Restart(recursion)) ||
               Stores(usage, Restart(recursion), out _) ||
               IsReceiverAcquiredByExtension(usage, recursion) ||
               IsAcquiredByIndexer(usage, recursion) ||
               IsHandledByWinForms();

        // The components dispose the control, and a form that is shown disposes itself when it is closed.
        bool IsHandledByWinForms()
        {
            return usage.Parent switch
            {
                ArgumentSyntax { Parent: ArgumentListSyntax { Parent: InvocationExpressionSyntax invocation } }
                    => Winform.IsComponentsAdd(invocation, recursion.SemanticModel, recursion.CancellationToken),
                MemberAccessExpressionSyntax { Parent: InvocationExpressionSyntax invocation }
                    => invocation.IsSymbol(KnownSymbols.SystemWindowsFormsControl.Show, recursion.SemanticModel, recursion.CancellationToken),
                _ => false,
            };
        }
    }
}
