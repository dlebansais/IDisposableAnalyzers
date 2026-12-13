namespace IDisposableAnalyzers.Test.IDISP017PreferUsingTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static class Diagnostics
{
    internal static class GivenAwayInCondition
    {
        private static readonly DisposeCallAnalyzer Analyzer = new();
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP017PreferUsing);

        [TestCase("var stream = File.OpenRead(string.Empty); if (!pool.TryReturn(stream)) { return; } ↓stream.Dispose();")]
        [TestCase("var stream = File.OpenRead(string.Empty); if (pool.TryReturn(stream)) { i++; } ↓stream.Dispose();")]
        [TestCase("var stream = File.OpenRead(string.Empty); if (pool.TryReturn(stream)) { throw new InvalidOperationException(); } ↓stream.Dispose();")]
        [TestCase("var stream = File.OpenRead(string.Empty); if (pool.TryReturn(stream)) { foreach (var c in string.Empty) { break; } } ↓stream.Dispose();")]
        [TestCase("var stream = File.OpenRead(string.Empty); if (pool.TryReturn(stream)) { Action action = () => { return; }; action(); } ↓stream.Dispose();")]
        [TestCase("var stream = File.OpenRead(string.Empty); if (HasHeader(stream)) { return; } ↓stream.Dispose();")]
        [TestCase("var stream = File.OpenRead(string.Empty); if (stream.ReadByte() == 1) { return; } ↓stream.Dispose();")]
        [TestCase("var stream = File.OpenRead(string.Empty); var isAccepted = pool.TryReturn(stream); if (!isAccepted) { return; } ↓stream.Dispose();")]
        public static void NotAcceptedWhenTheMethodLeaves(string statements)
        {
            var code = """
                namespace N
                {
                    using System;
                    using System.IO;
                    using System.Threading.Tasks;

                    public interface IPool
                    {
                        bool TryReturn(Stream stream);

                        ValueTask<bool> TryReturnAsync(Stream stream);
                    }

                    public abstract class Pool
                    {
                        public abstract bool Accept(Stream stream);
                    }

                    public class C
                    {
                        public async Task M(IPool pool, Pool other, Func<Stream, bool> give, bool flag)
                        {
                            await Task.Yield();
                            for (var i = 0; i < 2; i++)
                            {
                                STATEMENTS
                            }
                        }

                        private static bool HasHeader(Stream stream) => stream.ReadByte() == 1;
                    }
                }
                """.AssertReplace("STATEMENTS", statements);
            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }
    }
}
