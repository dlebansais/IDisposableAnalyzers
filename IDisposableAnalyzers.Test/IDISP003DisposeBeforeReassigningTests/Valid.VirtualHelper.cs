namespace IDisposableAnalyzers.Test.IDISP003DisposeBeforeReassigningTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid<T>
{
    [Test]
    public static void VirtualHelperCalledThroughBase()
    {
        var code = """
            namespace N
            {
                using System;
                using System.IO;

                public class C : IDisposable
                {
                    protected Stream? stream;

                    public void Dispose() => this.stream?.Dispose();

                    protected virtual void Close()
                    {
                        this.stream?.Dispose();
                    }
                }

                public class D : C
                {
                    public void Open(string path)
                    {
                        base.Close();
                        this.stream = File.OpenRead(path);
                    }

                    protected override void Close()
                    {
                    }
                }
            }
            """;
        RoslynAssert.Valid(Analyzer, code);
    }

    [Test]
    public static void OverrideHelperInSealedType()
    {
        var code = """
            namespace N
            {
                using System;
                using System.IO;

                public abstract class B : IDisposable
                {
                    protected Stream? stream;

                    public void Dispose() => this.stream?.Dispose();

                    protected abstract void Close();
                }

                public sealed class C : B
                {
                    public void Open(string path)
                    {
                        this.Close();
                        this.stream = File.OpenRead(path);
                    }

                    protected override void Close()
                    {
                        this.stream?.Dispose();
                    }
                }
            }
            """;
        RoslynAssert.Valid(Analyzer, code);
    }
}
