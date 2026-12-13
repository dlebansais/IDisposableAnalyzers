namespace IDisposableAnalyzers.Test.IDISP003DisposeBeforeReassigningTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

// ReSharper disable once UnusedTypeParameter
internal static partial class Valid<T>
{
    [Test]
    public static void ClosedBeforeReassigning()
    {
        var code = """
            namespace N
            {
                using System;
                using System.IO;

                public sealed class C : IDisposable
                {
                    private Stream? stream;

                    public void Open(string path)
                    {
                        this.stream?.Close();
                        this.stream = File.OpenRead(path);
                    }

                    public void Dispose() => this.stream?.Close();
                }
            }
            """;

        RoslynAssert.Valid(Analyzer, code);
    }
}
