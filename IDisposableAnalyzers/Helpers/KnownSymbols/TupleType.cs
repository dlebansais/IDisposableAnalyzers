namespace IDisposableAnalyzers;

using Gu.Roslyn.AnalyzerExtensions;

internal class TupleType : QualifiedType
{
    internal readonly QualifiedMethod Create;

    internal TupleType(string fullName)
        : base(fullName)
    {
        this.Create = new QualifiedMethod(this, nameof(this.Create));
    }
}
