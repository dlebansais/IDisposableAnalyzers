namespace IDisposableAnalyzers.Test.IDISP003DisposeBeforeReassigningTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    // The value was assigned by the same constructor, or by one that runs on the same instance.
    [TestCase("private C(Stream stream) { this.stream = stream; ↓this.stream = File.OpenRead(string.Empty); }", "new C(File.OpenRead(string.Empty))")]
    [TestCase("private C(Stream stream) { this.stream = stream; ↓this.stream = File.OpenRead(string.Empty); } private C(Stream stream, int n) : this(stream) { }", "new C(File.OpenRead(string.Empty), 1)")]
    [TestCase("private C(Stream stream) { this.stream = stream; ↓this.stream = File.OpenRead(string.Empty); } private C(Stream stream, int n) : this(stream) { } private C(Stream stream, bool b) : this(stream, 1) { }", "new C(File.OpenRead(string.Empty), true)")]
    [TestCase("public C(string path) { this.stream = File.OpenRead(path); } public C(FileInfo file) : this(file.FullName) { ↓this.stream = file.OpenRead(); }", "new C(string.Empty)")]
    public static void FieldAssignedTwiceOnTheSameInstanceWhenTheTypeCreatesAnInstance(string constructors, string expression)
    {
        var code = """
            namespace N
            {
                using System;
                using System.IO;

                public sealed class C : IDisposable
                {
                    private readonly Stream stream;

                    CONSTRUCTORS

                    public static C Create() => EXPRESSION;

                    public void Dispose() => this.stream.Dispose();
                }
            }
            """.AssertReplace("CONSTRUCTORS", constructors).AssertReplace("EXPRESSION", expression);

        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
    }
}
