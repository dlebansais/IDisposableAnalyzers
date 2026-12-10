namespace IDisposableAnalyzers.Test.IDISP016DoNotUseDisposedInstanceTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid
{
    internal static class TupleElement
    {
        [TestCase("var pair = (File.OpenRead(fileName), 1);", "pair.Item1.Dispose();", "_ = pair.Item2;")]
        [TestCase("var pair = (File.OpenRead(fileName), File.OpenRead(fileName));", "pair.Item1.Dispose();", "_ = pair.Item2.Length;")]
        [TestCase("var pair = (File.OpenRead(fileName), 1);", "pair.Item1.Dispose();", "pair.Item1 = File.OpenRead(fileName); _ = pair.Item1.Length;")]
        [TestCase("var pair = (File.OpenRead(fileName), 1);", "pair.Item1.Dispose();", "pair = (File.OpenRead(fileName), 2); _ = pair.Item1.Length;")]
        [TestCase("var pair = (File.OpenRead(fileName), 1);", "pair.Item1.Dispose();", "(pair.Item1, _) = (File.OpenRead(fileName), 2); _ = pair.Item1.Length;")]
        [TestCase("(Stream, int)? pair = (File.OpenRead(fileName), 1);", "pair.Value.Item1.Dispose();", "_ = pair.Value.Item2;")]
        [TestCase("(Stream, int)? pair = (File.OpenRead(fileName), 1);", "pair!.Value.Item1.Dispose();", "pair = (File.OpenRead(fileName), 2); _ = pair!.Value.Item1.Length;")]
        [TestCase("(Stream, int)? pair = (File.OpenRead(fileName), 1);", "pair.GetValueOrDefault().Item1.Dispose();", "pair = (File.OpenRead(fileName), 2); _ = pair.GetValueOrDefault().Item1.Length;")]
        public static void ElementNotUsedAfterDispose(string declaration, string dispose, string use)
        {
            var code = """
                #nullable enable
                namespace N
                {
                    using System.IO;

                    public static class C
                    {
                        public static void M(string fileName)
                        {
                            var pair = (File.OpenRead(fileName), 1);
                            pair.Item1.Dispose();
                            _ = pair.Item2;
                        }
                    }
                }
                """.AssertReplace("var pair = (File.OpenRead(fileName), 1);", declaration)
                   .AssertReplace("pair.Item1.Dispose();", dispose)
                   .AssertReplace("_ = pair.Item2;", use);

            RoslynAssert.Valid(Analyzer, Descriptor, code);
        }
    }
}
