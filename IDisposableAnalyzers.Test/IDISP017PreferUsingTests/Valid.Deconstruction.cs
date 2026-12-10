namespace IDisposableAnalyzers.Test.IDISP017PreferUsingTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid
{
    [TestCase("(stream, var n) = (File.OpenRead(\"b.txt\"), 1);")]
    [TestCase("((stream, var n), var m) = ((File.OpenRead(\"b.txt\"), 1), 2);")]
    [TestCase("(var n, stream) = (1, File.OpenRead(\"b.txt\"));")]
    public static void DisposeThenDeconstructionReassign(string deconstruction)
    {
        var code = """
            namespace N;

            using System;
            using System.IO;

            public static class C
            {
                public static void M()
                {
                    var stream = File.OpenRead("a.txt");
                    stream.Dispose();
                    DECONSTRUCTION
                    Console.WriteLine(stream.Length);
                    stream.Dispose();
                }
            }
            """.AssertReplace("DECONSTRUCTION", deconstruction);

        RoslynAssert.Valid(Analyzer, Descriptors.IDISP017PreferUsing, code);
    }
}
