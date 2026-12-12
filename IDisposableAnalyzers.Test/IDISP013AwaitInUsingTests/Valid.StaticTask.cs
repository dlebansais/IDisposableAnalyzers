namespace IDisposableAnalyzers.Test.IDISP013AwaitInUsingTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid
{
    // https://github.com/DotNetAnalyzers/IDisposableAnalyzers/issues/512
    [TestCase("internal static readonly Task<int> Value = Task.FromResult(1);", "Results.Value")]
    [TestCase("internal static Task<int> Value { get; } = Task.FromResult(1);", "Results.Value")]
    [TestCase("internal static readonly Task<int> Value = Task.FromResult(1);", "(Results.Value)")]
    [TestCase("internal static readonly Task<int> Value = Task.FromResult(1);", "value")]
    public static void StaticReadonlyMember(string member, string expression)
    {
        var code = """
            namespace N
            {
                using System.IO;
                using System.Threading.Tasks;

                public static class Results
                {
                    MEMBER
                }

                public class C
                {
                    private static readonly Task<int> value = Task.FromResult(1);

                    public static Task<int> Field => value;

                    public Task<int> M()
                    {
                        using var stream = File.OpenRead(string.Empty);
                        return EXPRESSION;
                    }
                }
            }
            """.AssertReplace("MEMBER", member).AssertReplace("EXPRESSION", expression);
        RoslynAssert.Valid(Analyzer, code);
    }
}
