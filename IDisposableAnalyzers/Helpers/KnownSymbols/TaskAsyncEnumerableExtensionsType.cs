namespace IDisposableAnalyzers;

using Gu.Roslyn.AnalyzerExtensions;

internal class TaskAsyncEnumerableExtensionsType : QualifiedType
{
    internal readonly QualifiedMethod ConfigureAwait;

    internal TaskAsyncEnumerableExtensionsType()
        : base("System.Threading.Tasks.TaskAsyncEnumerableExtensions")
    {
        this.ConfigureAwait = new QualifiedMethod(this, nameof(this.ConfigureAwait));
    }
}
