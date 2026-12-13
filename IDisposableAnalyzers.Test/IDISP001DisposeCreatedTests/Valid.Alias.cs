namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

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

    // The first local disposes the instance or gives it away.
    [TestCase("using var s = File.OpenRead(path); Stream alias = s; alias.Flush();")]
    [TestCase("using var s = File.OpenRead(path); Stream alias; alias = s; alias.Flush();")]
    [TestCase("using (var s = File.OpenRead(path)) { Stream alias = s; alias.Flush(); }")]
    [TestCase("using var s = File.OpenRead(path); object? o = s; o.GetHashCode(); o = null;")]
    [TestCase("using var s = File.OpenRead(path); var alias = b ? s : null; alias?.Flush();")]
    [TestCase("using var s = File.OpenRead(path); var alias = b switch { true => s, _ => other }; alias.Flush();")]
    [TestCase("using var s = File.OpenRead(path); var alias = (s as Stream) ?? other; alias.Flush();")]
    [TestCase("using var s = File.OpenRead(path); var alias = ((Stream)s)!; alias.Flush();")]
    [TestCase("using var s = File.OpenRead(path); using var t = File.OpenRead(path); var alias = b ? s : t; alias.Flush();")]
    [TestCase("using var s = File.OpenRead(path); Stream first = s; Stream second = first; second.Flush();")]
    [TestCase("var s = File.OpenRead(path); try { Stream alias = s; alias.Flush(); } finally { s.Dispose(); }")]
    [TestCase("Stream? s = null; try { s = File.OpenRead(path); Stream alias = s; alias.Flush(); } finally { s?.Dispose(); }")]
    [TestCase("Stream s; if (b) { s = File.OpenRead(path); } else { s = File.OpenWrite(path); } Stream alias = s; alias.Flush(); s.Dispose();")]
    [TestCase("Stream s = File.OpenRead(path); Stream alias = s; alias.Flush(); s.Dispose(); s = File.OpenRead(path); s.Dispose();")]
    [TestCase("var s = File.OpenRead(path); Stream alias = s; alias.Flush(); return s;")]
    [TestCase("var s = File.OpenRead(path); streams.Add(s); Stream alias = s; alias.Flush();")]
    [TestCase("using var s = File.OpenRead(path); Stream a; Stream c; (a, c) = (s, other); a.CopyTo(c);")]
    public static void AliasOfLocalThatIsDisposed(string statements)
    {
        var code = AliasCode.AssertReplace("STATEMENTS", statements);
        RoslynAssert.Valid(Analyzer, code);
    }

    [Test]
    public static void AliasOfOutParameter()
    {
        var code = """
            namespace N;

            using System.IO;

            public static class C
            {
                public static void M(string path, out Stream stream)
                {
                    stream = File.OpenRead(path);
                    var alias = stream;
                    alias.Flush();
                }
            }
            """;
        RoslynAssert.Valid(Analyzer, code);
    }
}
