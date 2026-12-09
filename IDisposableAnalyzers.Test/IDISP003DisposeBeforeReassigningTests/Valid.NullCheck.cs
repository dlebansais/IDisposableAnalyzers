namespace IDisposableAnalyzers.Test.IDISP003DisposeBeforeReassigningTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

// ReSharper disable once UnusedTypeParameter
internal static partial class Valid<T>
{
    [TestCase("this.stream == null")]
    [TestCase("this.stream == null && file != null")]
    [TestCase("file != null && this.stream == null")]
    [TestCase("this.stream is null")]
    [TestCase("ReferenceEquals(this.stream, null)")]
    [TestCase("Equals(this.stream, null)")]
    [TestCase("object.ReferenceEquals(this.stream, null)")]
    [TestCase("object.Equals(this.stream, null)")]
    public static void WhenNullCheckBefore(string nullCheck)
    {
        var code = @"
namespace N
{
    using System.IO;

    public class C
    {
        private Stream? stream;

        public void Update(string file)
        {
            if (this.stream == null)
            {
                this.stream = File.OpenRead(file);
            }
        }
    }
}".AssertReplace("this.stream == null", nullCheck);
        RoslynAssert.Valid(Analyzer, DisposableCode, code);
    }

    [TestCase("this.stream != null")]
    [TestCase("null != this.stream")]
    [TestCase("this.stream is not null")]
    [TestCase("file == null || this.stream != null")]
    public static void WhenNotNullGuardClauseReturnsBefore(string notNullCheck)
    {
        var code = @"
namespace N
{
    using System;
    using System.IO;

    public sealed class C : IDisposable
    {
        private Stream? stream;

        public void Open(string file)
        {
            if (this.stream != null)
            {
                return;
            }

            this.stream = File.OpenRead(file);
        }

        public void Dispose()
        {
            this.stream?.Dispose();
        }
    }
}".AssertReplace("this.stream != null", notNullCheck);
        RoslynAssert.Valid(Analyzer, DisposableCode, code);
    }

    [Test]
    public static void WhenNotNullGuardClauseThrowsBefore()
    {
        var code = @"
namespace N
{
    using System;
    using System.IO;

    public sealed class C : IDisposable
    {
        private Stream? stream;

        public void Open(string file)
        {
            if (this.stream != null)
                throw new InvalidOperationException();

            this.stream = File.OpenRead(file);
        }

        public void Dispose()
        {
            this.stream?.Dispose();
        }
    }
}";
        RoslynAssert.Valid(Analyzer, DisposableCode, code);
    }
}
