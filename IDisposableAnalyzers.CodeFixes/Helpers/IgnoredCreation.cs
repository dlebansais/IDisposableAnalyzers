namespace IDisposableAnalyzers;

using System.Threading;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

// IDISP004 is reported on the creation, which can be nested in a larger statement, as an argument or the receiver of a member access.
internal static class IgnoredCreation
{
    // A fix that uses the expression of the statement in place of the creation is valid only when that expression is still disposable.
    internal static bool IsDisposableStatement(ExpressionStatementSyntax statement, SemanticModel? semanticModel, CancellationToken cancellationToken)
    {
        return semanticModel is { } &&
               semanticModel.GetTypeInfo(statement.Expression, cancellationToken).Type is { } type &&
               Disposable.IsAssignableFrom(type, semanticModel.Compilation);
    }
}
