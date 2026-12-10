namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid<T>
{
    [Test]
    public static void OutParameterAssignedFromLocal()
    {
        var code = @"
namespace N
{
    using System.Diagnostics.CodeAnalysis;
    using System.IO;

    public static class C
    {
        public static bool TryOpen(string path, [NotNullWhen(true)] out Stream? result)
        {
            var stream = File.OpenRead(path);
            if (stream.Length == 0)
            {
                stream.Dispose();
                result = null;
                return false;
            }

            result = stream;
            return true;
        }
    }
}";
        RoslynAssert.Valid(Analyzer, code);
    }

    [TestCase("out Stream result", "result = stream;")]
    [TestCase("out Stream? result", "result = flag ? stream : null;")]
    [TestCase("out object result", "result = (object)stream;")]
    public static void OutParameterAssignedFromLocalShapes(string parameter, string assignment)
    {
        var code = @"
namespace N
{
    using System.IO;

    public static class C
    {
        public static bool TryOpen(string path, bool flag, out Stream result)
        {
            var stream = File.OpenRead(path);
            result = stream;
            return true;
        }
    }
}".AssertReplace("out Stream result", parameter)
  .AssertReplace("result = stream;", assignment);
        RoslynAssert.Valid(Analyzer, code);
    }
}
