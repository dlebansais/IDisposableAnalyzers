namespace IDisposableAnalyzers.Test.IDISP017PreferUsingTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

// A using would dispose the instance that the method accepted.
internal static partial class Valid
{
    [TestCase("var stream = File.OpenRead(string.Empty); if (pool.TryReturn(stream)) { return; } stream.Dispose();")]
    [TestCase("var stream = File.OpenRead(string.Empty); if (pool.TryReturn(stream)) return; stream.Dispose();")]
    [TestCase("var stream = File.OpenRead(string.Empty); if (pool.TryReturn(stream)) { continue; } stream.Dispose();")]
    [TestCase("var stream = File.OpenRead(string.Empty); if (pool.TryReturn(stream)) { break; } stream.Dispose();")]
    [TestCase("var stream = File.OpenRead(string.Empty); if (pool.TryReturn(stream) == true) { return; } stream.Dispose();")]
    [TestCase("var stream = File.OpenRead(string.Empty); if (flag && pool.TryReturn(stream)) { return; } stream.Dispose();")]
    [TestCase("var stream = File.OpenRead(string.Empty); if (pool.TryReturn(stream) && flag) { return; } stream.Dispose();")]
    [TestCase("var stream = File.OpenRead(string.Empty); if (!pool.TryReturn(stream)) { i++; } else { return; } stream.Dispose();")]
    [TestCase("var stream = File.OpenRead(string.Empty); if (pool?.TryReturn(stream) == true) { return; } stream.Dispose();")]
    [TestCase("var stream = File.OpenRead(string.Empty); if (await pool.TryReturnAsync(stream)) { return; } stream.Dispose();")]
    [TestCase("var stream = File.OpenRead(string.Empty); if (await pool.TryReturnAsync(stream).ConfigureAwait(false)) { return; } stream.Dispose();")]
    [TestCase("var stream = File.OpenRead(string.Empty); if (other.Accept(stream)) { return; } stream.Dispose();")]
    [TestCase("var stream = File.OpenRead(string.Empty); if (give(stream)) { return; } stream.Dispose();")]
    [TestCase("var stream = File.OpenRead(string.Empty); var isAccepted = pool.TryReturn(stream); if (isAccepted) { return; } stream.Dispose();")]
    [TestCase("var stream = File.OpenRead(string.Empty); bool isAccepted; isAccepted = pool.TryReturn(stream); if (isAccepted) { return; } stream.Dispose();")]
    public static void GivenAwayInCondition(string statements)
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
        RoslynAssert.Valid(Analyzer, code);
    }
}
