namespace IDisposableAnalyzers.Test.IDISP003DisposeBeforeReassigningTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class CodeFix
{
    internal static class TearDownThrowExpression
    {
        private static readonly DisposeInTearDownFix Fix = new();

        [Test]
        public static void NoFixWhenTearDownIsThrowExpression()
        {
            var code = """
                namespace N;

                using System;
                using System.IO;
                using NUnit.Framework;

                public class Tests
                {
                    private Stream? stream;

                    [SetUp]
                    public void SetUp()
                    {
                        ↓this.stream = File.OpenRead(string.Empty);
                    }

                    [TearDown]
                    public void TearDown() => throw new NotImplementedException();
                }
                """;

            RoslynAssert.NoFix(Analyzer, Fix, ExpectedDiagnostic, code);
        }
    }
}
