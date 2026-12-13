namespace IDisposableAnalyzers.Test.IDISP003DisposeBeforeReassigningTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

// ReSharper disable once UnusedTypeParameter
internal static partial class Valid<T>
{
    // LazyInitializer.EnsureInitialized assigns only a location that has no value.
    [TestCase("LazyInitializer.EnsureInitialized(ref this.stream, Create)")]
    [TestCase("LazyInitializer.EnsureInitialized(ref this.stream, () => File.OpenRead(\"b\"))")]
    [TestCase("LazyInitializer.EnsureInitialized(ref this.stream, ref this.gate, Create)")]
    [TestCase("LazyInitializer.EnsureInitialized(ref this.stream, ref this.isInitialized, ref this.gate, Create)!")]
    [TestCase("Get(ref this.stream)")]
    public static void LazyInitializerEnsureInitialized(string call)
    {
        var code = """
            namespace N;

            using System;
            using System.IO;
            using System.Threading;

            public sealed class C : IDisposable
            {
                private FileStream? stream;
                private bool isInitialized = false;
                private object? gate = new();

                public bool IsInitialized => this.isInitialized && this.gate is not null;

                public FileStream M() => CALL;

                public void Reset()
                {
                    this.stream?.Dispose();
                    this.stream = File.OpenRead("c");
                }

                public void Dispose() => this.stream?.Dispose();

                private static FileStream Create() => File.OpenRead("a");

                private static FileStream Get(ref FileStream? location) => LazyInitializer.EnsureInitialized(ref location, Create);
            }
            """.AssertReplace("CALL", call);
        RoslynAssert.Valid(Analyzer, code);
    }
}
