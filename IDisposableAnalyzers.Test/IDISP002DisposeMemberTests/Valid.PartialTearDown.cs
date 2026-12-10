namespace IDisposableAnalyzers.Test.IDISP002DisposeMemberTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid
{
    [Test]
    public static void FieldAssignedInSetUpAndDisposedInPartialTearDownImplementation()
    {
        var code = """
            namespace N
            {
                using System.IO;
                using NUnit.Framework;

                [TestFixture]
                public partial class Tests
                {
                    private Stream? t;

                    [SetUp]
                    public void SetUp()
                    {
                        this.t = File.OpenRead(string.Empty);
                    }

                    [TearDown]
                    public partial void TearDown();
                }

                public partial class Tests
                {
                    public partial void TearDown()
                    {
                        this.t?.Dispose();
                    }
                }
            }
            """;

        RoslynAssert.Valid(Analyzer, code);
    }
}
