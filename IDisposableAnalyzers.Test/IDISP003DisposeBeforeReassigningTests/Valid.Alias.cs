namespace IDisposableAnalyzers.Test.IDISP003DisposeBeforeReassigningTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

// ReSharper disable once UnusedTypeParameter
internal static partial class Valid<T>
{
    private const string AliasCode = """
        namespace N;

        using System.Collections.Generic;
        using System.IO;

        public static class C
        {
            public static Stream? M(string path, bool b, List<Stream> streams, Stream other)
            {
                if (path.Length > 0)
                {
                    STATEMENTS
                }

                return null;
            }

            private static void Open(string path, out Stream? stream) => stream = File.OpenRead(path);
        }
        """;

    // Another local disposes the previous value or gives it away.
    [TestCase("using var s = File.OpenRead(path); object? o = s; o.GetHashCode(); o = null;")]
    [TestCase("using var s = File.OpenRead(path); Stream? alias = b ? s : other; alias.Flush(); alias = null;")]
    [TestCase("using var s = File.OpenRead(path); using var t = File.OpenRead(path); Stream alias = s; alias.Flush(); alias = t; alias.Flush();")]
    [TestCase("var s = File.OpenRead(path); Stream? alias = s; alias.Flush(); alias = null; s.Dispose();")]
    [TestCase("Stream? last = null; foreach (var x in path) { var s = File.OpenRead(path); streams.Add(s); last = s; } last?.Flush();")]
    public static void AliasOfLocalThatIsDisposed(string statements)
    {
        var code = AliasCode.AssertReplace("STATEMENTS", statements);
        RoslynAssert.Valid(Analyzer, code);
    }
}
