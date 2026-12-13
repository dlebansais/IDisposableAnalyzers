namespace IDisposableAnalyzers.Test.IDISP017PreferUsingTests;

using Gu.Roslyn.Asserts;
using Microsoft.CodeAnalysis;
using NUnit.Framework;

// The case without using is in CodeFix.
internal static partial class Valid
{
    [TestCase("using var server = File.OpenRead(string.Empty); using var client = File.OpenRead(string.Empty); server.Dispose(); client.ReadByte();")]
    [TestCase("using FileStream server = File.OpenRead(string.Empty), client = File.OpenRead(string.Empty); server.Dispose(); client.ReadByte();")]
    [TestCase("using (var server = File.OpenRead(string.Empty)) { server.ReadByte(); server.Dispose(); }")]
    public static void DisposedEarlyWhenDeclaredWithUsing(string statements)
    {
        var code = """
            namespace N
            {
                using System.IO;

                public class C
                {
                    public void M()
                    {
                        STATEMENTS
                    }
                }
            }
            """.AssertReplace("STATEMENTS", statements);
        RoslynAssert.Valid(Analyzer, code);
    }

    [TestCase("await using var server = File.OpenRead(string.Empty); await server.DisposeAsync();")]
    [TestCase("await using var server = File.OpenRead(string.Empty); await server.DisposeAsync().ConfigureAwait(false);")]
    [TestCase("await using (var server = File.OpenRead(string.Empty)) { await server.DisposeAsync(); }")]
    public static void DisposedEarlyWhenDeclaredWithAwaitUsing(string statements)
    {
        var code = """
            namespace N
            {
                using System.IO;
                using System.Threading.Tasks;

                public class C
                {
                    public async Task M()
                    {
                        STATEMENTS
                    }
                }
            }
            """.AssertReplace("STATEMENTS", statements);
        RoslynAssert.Valid(Analyzer, code);
    }

    [Test]
    public static void DisposedEarlyWhenDeclaredWithUsingInTopLevelStatements()
    {
        var code = """
            using System.IO;

            using var server = File.OpenRead(string.Empty);
            server.Dispose();
            """;
        RoslynAssert.Valid(Analyzer, code, settings: Settings.Default.WithCompilationOptions(x => x.WithOutputKind(OutputKind.ConsoleApplication)));
    }
}
