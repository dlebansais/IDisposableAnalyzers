namespace IDisposableAnalyzers.Test.IDISP003DisposeBeforeReassigningTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class CodeFix
{
    [Test]
    public static void VirtualHelperOverriddenWithoutDispose()
    {
        var code = """
            namespace N
            {
                using System;
                using System.IO;

                public class C : IDisposable
                {
                    protected Stream? stream;

                    public void Open(string path)
                    {
                        this.Close();
                        ↓this.stream = File.OpenRead(path);
                    }

                    protected virtual void Close()
                    {
                        this.stream?.Dispose();
                    }

                    public void Dispose() => this.stream?.Dispose();
                }

                public class D : C
                {
                    protected override void Close()
                    {
                    }
                }
            }
            """;
        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
    }

    [TestCase("Close();")]
    [TestCase("this.Close();")]
    public static void OverrideHelperInDerivedTypeThatIsNotSealed(string call)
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

                public class C : B
                {
                    public void Open(string path)
                    {
                        this.Close();
                        ↓this.stream = File.OpenRead(path);
                    }

                    protected override void Close()
                    {
                        this.stream?.Dispose();
                    }
                }
            }
            """.AssertReplace("this.Close();\r\n            ↓this.stream", $"{call}\r\n            ↓this.stream");
        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
    }
}
