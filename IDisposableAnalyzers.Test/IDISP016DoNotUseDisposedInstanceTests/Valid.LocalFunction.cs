namespace IDisposableAnalyzers.Test.IDISP016DoNotUseDisposedInstanceTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid
{
    internal static class LocalFunction
    {
        [TestCase("void Reopen() { stream = File.OpenRead(fileName); Console.WriteLine(stream.Length); }")]
        [TestCase("void Reopen() { Open(); Console.WriteLine(stream.Length); } void Open() => stream = File.OpenRead(fileName);")]
        [TestCase("void Reopen() => stream = File.OpenRead(Path.Combine(Environment.CurrentDirectory, fileName));")]
        public static void LocalFunctionReassignsBeforeUse(string localFunction)
        {
            var code = """
                namespace N
                {
                    using System;
                    using System.IO;

                    public static class C
                    {
                        public static void M(string fileName)
                        {
                            var stream = File.OpenRead(fileName);
                            stream.Dispose();
                            Reopen();
                            stream.Dispose();

                            void Reopen() { stream = File.OpenRead(fileName); Console.WriteLine(stream.Length); }
                        }
                    }
                }
                """.AssertReplace("void Reopen() { stream = File.OpenRead(fileName); Console.WriteLine(stream.Length); }", localFunction);

            RoslynAssert.Valid(Analyzer, Descriptor, code);
        }
    }
}
