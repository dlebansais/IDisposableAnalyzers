namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

// ReSharper disable once UnusedTypeParameter
internal static partial class Valid<T>
{
    private const string CoalesceCode = """
        namespace N;

        using System;
        using System.Collections.Generic;
        using System.IO;

        public static class C
        {
            public static Stream? M(string path, bool b, List<Stream> streams, Stream? stream = null)
            {
                if (path.Length > 0)
                {
                    STATEMENTS
                }

                return null;
            }

            private static void Use(Func<Stream> create) => Console.WriteLine(create);
        }
        """;

    [TestCase("stream ??= File.OpenRead(path); stream.Flush(); return stream;")]
    [TestCase("stream ??= File.OpenRead(path); stream.Flush(); stream.Dispose();")]
    [TestCase("stream ??= File.OpenRead(path); using (stream) { stream.Flush(); }")]
    [TestCase("stream ??= File.OpenRead(path); streams.Add(stream);")]
    [TestCase("return stream ??= File.OpenRead(path);")]
    [TestCase("streams.Add(stream ??= File.OpenRead(path));")]
    [TestCase("Stream result; result = stream ??= File.OpenRead(path); return result;")]
    [TestCase("using var result = stream ??= File.OpenRead(path); result.Flush();")]
    [TestCase("stream ??= streams[0]; stream.Flush();")]
    [TestCase("stream ??= null; stream?.Flush();")]
    [TestCase("using var file = File.OpenRead(path); stream ??= file; stream.Flush();")]
    [TestCase("Stream? local = null; foreach (var x in path) { local ??= File.OpenRead(path); local.WriteByte((byte)x); } local?.Dispose();")]

    // The value is disposed only when the method created it.
    [TestCase("var isOwner = stream is null; stream ??= File.OpenRead(path); try { stream.Flush(); } finally { if (isOwner) { stream.Dispose(); } }")]

    // The instance is created once, and returned each time.
    [TestCase("Stream? cached = null; Use(() => cached ??= File.OpenRead(path));")]
    [TestCase("Stream? cached = null; Use(Get); Stream Get() => cached ??= File.OpenRead(path);")]
    public static void CoalesceAssignment(string statements)
    {
        var code = CoalesceCode.AssertReplace("STATEMENTS", statements);
        RoslynAssert.Valid(Analyzer, code);
    }

    [Test]
    public static void CoalesceAssignmentOfRefParameter()
    {
        var code = """
            namespace N;

            using System.IO;

            public static class C
            {
                internal static void M(string path, ref Stream? stream)
                {
                    stream ??= File.OpenRead(path);
                }
            }
            """;
        RoslynAssert.Valid(Analyzer, code);
    }
}
