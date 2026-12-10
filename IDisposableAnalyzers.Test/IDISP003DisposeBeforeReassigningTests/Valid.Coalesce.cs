namespace IDisposableAnalyzers.Test.IDISP003DisposeBeforeReassigningTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

// ReSharper disable once UnusedTypeParameter
internal static partial class Valid<T>
{
    [TestCase("this.stream = this.stream ?? File.OpenRead(string.Empty);")]
    [TestCase("this.stream = stream ?? File.OpenRead(string.Empty);")]
    [TestCase("stream = this.stream ?? File.OpenRead(string.Empty);")]
    [TestCase("this.stream = (this.stream ?? File.OpenRead(string.Empty));")]
    public static void LazyCoalesceSelfAssignment(string assignment)
    {
        var code = @"
namespace N
{
    using System;
    using System.IO;

    public sealed class C : IDisposable
    {
        private Stream? stream;

        public Stream Stream
        {
            get
            {
                this.stream = this.stream ?? File.OpenRead(string.Empty);
                return this.stream;
            }
        }

        public void Dispose()
        {
            this.stream?.Dispose();
        }
    }
}".AssertReplace("this.stream = this.stream ?? File.OpenRead(string.Empty);", assignment);
        RoslynAssert.Valid(Analyzer, code);
    }

    [TestCase("public Stream Get() => this.stream ??= File.OpenRead(string.Empty);")]
    [TestCase("public Stream Get() => this.stream ?? (this.stream = File.OpenRead(string.Empty));")]
    [TestCase("public Stream Get() => this.stream = this.stream ?? File.OpenRead(string.Empty);")]
    [TestCase("public Stream Get() { if (this.stream == null) { this.stream = File.OpenRead(string.Empty); } return this.stream; }")]
    public static void LazyCoalesceWithOtherLazyAssignment(string member)
    {
        var code = @"
namespace N
{
    using System;
    using System.IO;

    public sealed class C : IDisposable
    {
        private Stream? stream;

        public Stream Stream => this.stream ?? (this.stream = File.OpenRead(string.Empty));

        public Stream Get() => this.stream ??= File.OpenRead(string.Empty);

        public void Dispose() => this.stream?.Dispose();
    }
}".AssertReplace("public Stream Get() => this.stream ??= File.OpenRead(string.Empty);", member);
        RoslynAssert.Valid(Analyzer, code);
    }
}
