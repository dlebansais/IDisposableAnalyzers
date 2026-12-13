namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

// ReSharper disable once UnusedTypeParameter
internal static partial class Valid<T>
{
    private const string MovedCode = """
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
        }
        """;

    // The local that gets the instance disposes it or gives it away.
    [TestCase("Stream? last = null; foreach (var x in path) { var s = File.OpenRead(path); last?.Dispose(); last = s; } return last;")]
    [TestCase("Stream? last = null; foreach (var x in path) { var s = File.OpenRead(path); last?.Dispose(); last = s; } last?.Dispose();")]
    [TestCase("Stream? last = null; try { foreach (var x in path) { var s = File.OpenRead(path); last?.Dispose(); last = s; } } finally { last?.Dispose(); }")]
    [TestCase("Stream? best = null; foreach (var x in path) { var s = File.OpenRead(path); if (best is null) { best = s; } else if (s.Length > best.Length) { best.Dispose(); best = s; } else { s.Dispose(); } } return best;")]
    [TestCase("Stream? result = null; if (b) { var s = File.OpenRead(path); s.ReadByte(); result = s; } return result;")]
    [TestCase("Stream? result; if (b) { var s = File.OpenRead(path); result = s; } else { result = null; } return result;")]
    [TestCase("var s = File.OpenRead(path); Stream r; r = s; return r;")]
    [TestCase("var s = File.OpenRead(path); Stream r; r = s; r.Dispose();")]
    [TestCase("var s = File.OpenRead(path); Stream r; r = (Stream)s; using (r) { r.Flush(); }")]
    [TestCase("var s = File.OpenRead(path); Stream r; r = s; streams.Add(r);")]
    [TestCase("var s = File.OpenRead(path); Stream r; r = s; r.Dispose(); r = other; r.Flush();")]
    [TestCase("var s = File.OpenRead(path); Stream r; Stream t; r = s; t = r; return t;")]
    [TestCase("var s = File.OpenRead(path); Stream r = s; Stream t; t = r; return t;")]
    [TestCase("Stream s; s = File.OpenRead(path); Stream r; r = s; return r;")]
    [TestCase("var s = File.OpenRead(path); other = s; return other;")]
    public static void LocalMovedToLocal(string statements)
    {
        var code = MovedCode.AssertReplace("STATEMENTS", statements);
        RoslynAssert.Valid(Analyzer, code);
    }
}
