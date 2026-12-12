namespace IDisposableAnalyzers.Test.IDISP003DisposeBeforeReassigningTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

// ReSharper disable once UnusedTypeParameter
internal static partial class Valid<T>
{
    // The constructors run on different instances, also when the type creates one of them.
    [TestCase("public C(string path) { this.stream = File.OpenRead(path); } public C(FileInfo file) { this.stream = file.OpenRead(); }", "new C(string.Empty)")]
    [TestCase("public C(string path) { this.stream = File.OpenRead(path); } public C(FileInfo file) { this.stream = file.OpenRead(); }", "new N.C(string.Empty)")]
    [TestCase("private C(string path) { this.stream = File.OpenRead(path); } private C(FileInfo file) { this.stream = file.OpenRead(); }", "flag ? new C(string.Empty) : new C(new FileInfo(string.Empty))")]
    [TestCase("private C(Stream stream) { this.stream = stream; } public C(FileInfo file) { this.stream = file.OpenRead(); }", "new C(File.OpenRead(string.Empty))")]
    [TestCase("public C(string path) { this.stream = File.OpenRead(path); } public C(FileInfo file) : this(file, 1) { } private C(FileInfo file, int n) { this.stream = file.OpenRead(); }", "new C(string.Empty)")]
    [TestCase("public C(FileInfo file) { this.stream = file.OpenRead(); } private C(string path) : this(new FileInfo(path)) { this.stream.Dispose(); this.stream = File.OpenRead(path); }", "new C(string.Empty)")]
    public static void FieldAssignedInTwoConstructorsWhenTheTypeCreatesAnInstance(string constructors, string expression)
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

                    public static C Create(bool flag) => EXPRESSION;

                    public void Dispose() => this.stream.Dispose();
                }
            }
            """.AssertReplace("CONSTRUCTORS", constructors).AssertReplace("EXPRESSION", expression);

        RoslynAssert.Valid(Analyzer, Descriptor, code);
    }
}
