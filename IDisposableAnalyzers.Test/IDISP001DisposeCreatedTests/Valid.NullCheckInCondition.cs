namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid<T>
{
    // The local is null when the condition is false.
    [TestCase("if (stream is not null || flag) { return stream; }")]
    [TestCase("if (flag || stream is not null) { return stream; }")]
    [TestCase("if (stream != null || flag) { return stream; }")]
    [TestCase("if (null != stream || flag) { return stream; }")]
    [TestCase("if (stream is { } || flag) { return stream; }")]
    [TestCase("if (stream is object) { return stream; }")]
    [TestCase("if (stream is object) { stream.Dispose(); }")]
    [TestCase("if (stream is object || flag) { return stream; }")]
    [TestCase("if (!(stream is object)) { n--; } else { return stream; }")]
    [TestCase("if (stream is not object) { n--; } else { return stream; }")]
    [TestCase("if (stream is not null || flag || n > 10) { return stream; }")]
    [TestCase("if ((stream is not null || flag) || n > 10) { return stream; }")]
    [TestCase("if ((stream is not null)) { return stream; }")]
    [TestCase("if (!(stream is null) || flag) { return stream; }")]
    [TestCase("if (!(stream is null && flag)) { return stream; }")]
    [TestCase("if ((stream is not null || flag) && (n > 10 || stream is not null)) { return stream; }")]
    [TestCase("if (stream is not null || flag) { stream?.Dispose(); return null; }")]
    [TestCase("if (stream is null) { n--; } else { return stream; }")]
    [TestCase("if (stream == null) { n--; } else { stream.Dispose(); }")]
    [TestCase("if (stream is null) { n--; } else if (flag) { return stream; } else { stream.Dispose(); }")]
    public static void NullCheckInCondition(string statement)
    {
        var code = """
            namespace N
            {
                using System.IO;

                public class C
                {
                    public FileStream? M(int n, bool flag)
                    {
                        while (true)
                        {
                            FileStream? stream = TryOpen(n);
                            STATEMENT
                            n++;
                        }
                    }

                    private static FileStream? TryOpen(int n) => n == 3 ? File.OpenRead(string.Empty) : null;
                }
            }
            """.AssertReplace("STATEMENT", statement);
        RoslynAssert.Valid(Analyzer, code);
    }
}
