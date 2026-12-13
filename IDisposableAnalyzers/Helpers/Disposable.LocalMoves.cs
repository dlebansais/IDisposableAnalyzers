namespace IDisposableAnalyzers;

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Runtime.CompilerServices;

using Gu.Roslyn.AnalyzerExtensions;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

internal static partial class Disposable
{
    // Follows an instance from a local to the local that it is assigned to, as in result = stream; and from there to the next one.
    // The analyzers follow the same locals many times when a method assigns the same instance to many of them, so the results are kept.
    private sealed class LocalMoves
    {
        private static readonly ConditionalWeakTable<Compilation, LocalMoves> Cache = new();

        private readonly ConcurrentDictionary<ISymbol, ImmutableArray<ExpressionSyntax>> usages = new(SymbolEqualityComparer.Default);
        private readonly ConcurrentDictionary<ExpressionSyntax, ISymbol?> holders = new();
        private readonly ConcurrentDictionary<ExpressionSyntax, bool> handled = new();
        private readonly ConcurrentDictionary<ExpressionSyntax, bool> handledWithoutMove = new();

        internal static LocalMoves For(Compilation compilation) => Cache.GetValue(compilation, _ => new LocalMoves());

        internal ImmutableArray<ExpressionSyntax> Usages(LocalOrParameter localOrParameter, Recursion recursion)
        {
            if (!this.usages.TryGetValue(localOrParameter.Symbol, out var result))
            {
                using var walker = UsagesWalker.Borrow(localOrParameter, recursion.SemanticModel, recursion.CancellationToken);
                result = ImmutableArray.CreateRange<ExpressionSyntax>(walker.Usages);
                _ = this.usages.TryAdd(localOrParameter.Symbol, result);
            }

            return result;
        }

        // The usages of the instance that the local or parameter has at the location. Those before the last assignment, or after the next one, are usages of other instances.
        internal List<ExpressionSyntax> UsagesOfInstance(LocalOrParameter localOrParameter, ExpressionSyntax location, Recursion recursion, out SyntaxNode? assignment)
        {
            assignment = null;
            var result = new List<ExpressionSyntax>();
            foreach (var usage in this.Usages(localOrParameter, recursion))
            {
                if (!IsWritten(usage))
                {
                    if (usage != location)
                    {
                        result.Add(usage);
                    }
                }
                else if (usage.SpanStart < location.SpanStart)
                {
                    assignment = usage.Parent;
                    result.Clear();
                }
                else if (location.IsExecutedBefore(usage) != ExecutedBefore.No)
                {
                    break;
                }
            }

            return result;
        }

        // The symbol that gets the value of the usage in var x = usage or x = usage.
        internal ISymbol? MovedTo(ExpressionSyntax usage, Recursion recursion)
        {
            if (!this.holders.TryGetValue(usage, out var result))
            {
                result = Find(Identity(usage, Restart(recursion)) ?? usage);
                _ = this.holders.TryAdd(usage, result);
            }

            return result;

            ISymbol? Find(ExpressionSyntax value)
            {
                return value.Parent switch
                {
                    EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax declarator } => recursion.SemanticModel.SemanticModelFor(declarator)?.GetDeclaredSymbol(declarator, recursion.CancellationToken),
                    AssignmentExpressionSyntax { RawKind: (int)SyntaxKind.SimpleAssignmentExpression, Left: { } left, Right: { } right } when right == value => recursion.SemanticModel.GetSymbolSafe(left, recursion.CancellationToken),
                    _ => null,
                };
            }
        }

        internal bool IsHandledWithoutMove(ExpressionSyntax location, Func<bool> isHandled) => this.handledWithoutMove.GetOrAdd(location, _ => isHandled());

        // True when the usage assigns the instance to a local that disposes it or gives it away.
        internal bool IsMovedToHandledLocal(ExpressionSyntax usage, Recursion recursion)
        {
            if (!this.handled.TryGetValue(usage, out var result))
            {
                result = this.IsMovedToHandledLocal(usage, recursion, x => this.IsMovedToHandledLocal(x, recursion), excluded: null);
                _ = this.handled.TryAdd(usage, result);
            }

            return result;
        }

        // As above, but the instance must not pass through one of the excluded symbols.
        internal bool IsMovedToHandledLocal(ExpressionSyntax usage, PooledSet<ISymbol> excluded, Recursion recursion)
        {
            return this.IsMovedToHandledLocal(usage, recursion) &&
                   this.IsMovedToHandledLocal(usage, recursion, x => this.IsMovedToHandledLocal(x, excluded, recursion), excluded);
        }

        private bool IsMovedToHandledLocal(ExpressionSyntax usage, Recursion recursion, Func<ExpressionSyntax, bool> isMovedToHandledLocal, PooledSet<ISymbol>? excluded)
        {
            if (this.MovedTo(usage, recursion) is not { } symbol ||
                symbol is not (ILocalSymbol or IParameterSymbol { RefKind: RefKind.None }) ||
                excluded?.Contains(symbol) == true ||
                !LocalOrParameter.TryCreate(symbol, out var holder))
            {
                return false;
            }

            // ShouldNotDispose follows a declaration, such as var x = value, itself.
            var isDeclaration = (Identity(usage, Restart(recursion)) ?? usage).Parent is EqualsValueClauseSyntax;
            return UsagesOfValue().Any(x => (!isDeclaration && ShouldNotDispose(x, recursion)) ||
                                            isMovedToHandledLocal(x));

            // Only the usages after the assignment, before the local gets another value.
            IEnumerable<ExpressionSyntax> UsagesOfValue()
            {
                return this.Usages(holder, recursion)
                           .SkipWhile(x => x.SpanStart < usage.SpanStart)
                           .TakeWhile(x => !IsWritten(x) || usage.IsExecutedBefore(x) == ExecutedBefore.No)
                           .Where(x => !IsWritten(x));
            }
        }
    }
}
