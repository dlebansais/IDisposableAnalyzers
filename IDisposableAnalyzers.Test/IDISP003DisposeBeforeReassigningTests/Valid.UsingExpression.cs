namespace IDisposableAnalyzers.Test.IDISP003DisposeBeforeReassigningTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

// ReSharper disable once UnusedTypeParameter
internal static partial class Valid<T>
{
    private const string UsingExpressionCode = """
        namespace N;

        using System;
        using System.IO;
        using System.Threading.Tasks;

        public sealed class C : IDisposable
        {
            private Stream? stream;

            public void Open(string path)
            {
                this.stream?.Dispose();
                this.stream = File.OpenRead(path);
            }

            public async Task M(string path, bool b, C other)
            {
                await Task.Yield();
                STATEMENTS
            }

            public void Dispose() => this.stream?.Dispose();

            private void Close()
            {
                using (this.stream) { HELPER }
            }

            private static bool TryOpen(string path, out Stream result)
            {
                result = File.OpenRead(path);
                return true;
            }
        }
        """;

    [TestCase("using (this.stream) { this.stream?.Flush(); } this.stream = File.OpenRead(path);")]
    [TestCase("using (stream) { } this.stream = null;")]
    [TestCase("using (this.stream!) { } this.stream = null;")]
    [TestCase("using ((IDisposable?)this.stream) { } this.stream = null;")]
    [TestCase("await using (this.stream) { } this.stream = null;")]
    [TestCase("using (this.stream) { this.stream = null; }")]
    [TestCase("if (b) { using (this.stream) { } } this.stream = null;")]
    [TestCase("if (this.stream is { } x) { using (x) { } } this.stream = null;")]
    [TestCase("foreach (var c in path) { using (this.stream) { } this.stream = File.OpenRead(path); }")]
    [TestCase("using (other.stream) { } other.stream = null;")]
    [TestCase("using (this.stream) { } TryOpen(path, out this.stream);")]
    public static void MemberDisposedByUsingExpression(string statements)
    {
        var code = UsingExpressionCode.AssertReplace("STATEMENTS", statements).AssertReplace("HELPER", string.Empty);

        RoslynAssert.Valid(Analyzer, code);
    }

    [TestCase("using (x) { } x = File.OpenRead(path);")]
    [TestCase("using (x) { x.Flush(); } x = File.OpenRead(path); using (x) { x.Flush(); } x = File.OpenRead(path);")]
    [TestCase("using (x) { } TryOpen(path, out x);")]
    public static void LocalDisposedByUsingExpression(string statements)
    {
        var code = UsingExpressionCode.AssertReplace("STATEMENTS", $"Stream x = File.OpenRead(path); {statements} using (x) {{ }}").AssertReplace("HELPER", string.Empty);

        RoslynAssert.Valid(Analyzer, code);
    }

    [TestCase("")]
    [TestCase("this.stream = null;")]
    public static void MemberDisposedByUsingExpressionInHelper(string statement)
    {
        var code = UsingExpressionCode.AssertReplace("STATEMENTS", "this.Close(); this.stream = File.OpenRead(path);").AssertReplace("HELPER", statement);

        RoslynAssert.Valid(Analyzer, code);
    }

    [Test]
    public static void BackingFieldDisposedByUsingExpressionInSetter()
    {
        var code = """
            namespace N;

            using System;
            using System.IO;

            public sealed class C : IDisposable
            {
                private Stream? stream;

                private Stream? P
                {
                    get => this.stream;
                    set
                    {
                        using (this.stream)
                        {
                        }

                        this.stream = value;
                    }
                }

                public void M(string path) => this.P = File.OpenRead(path);

                public void Dispose() => this.stream?.Dispose();
            }
            """;

        RoslynAssert.Valid(Analyzer, code);
    }
}
