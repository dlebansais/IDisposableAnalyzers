namespace IDisposableAnalyzers.Test.IDISP023ReferenceTypeInFinalizerContextTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid
{
    internal static class StaticCall
    {
        [TestCase("Marshal.FreeHGlobal(this.buffer);")]
        [TestCase("NativeMethods.Free(this.buffer);")]
        public static void DisposeBoolCallsHelperThatCallsStaticMethod(string call)
        {
            var code = """
                namespace N;

                using System;
                using System.Runtime.InteropServices;

                public class C : IDisposable
                {
                    private IntPtr buffer = Marshal.AllocHGlobal(16);

                    ~C()
                    {
                        this.Dispose(false);
                    }

                    public void Dispose()
                    {
                        this.Dispose(true);
                        GC.SuppressFinalize(this);
                    }

                    protected virtual void Dispose(bool disposing)
                    {
                        this.Free();
                    }

                    private void Free()
                    {
                        Marshal.FreeHGlobal(this.buffer);
                        this.buffer = IntPtr.Zero;
                    }
                }

                internal static class NativeMethods
                {
                    [DllImport("kernel32.dll")]
                    internal static extern IntPtr LocalFree(IntPtr hMem);

                    internal static void Free(IntPtr p) => LocalFree(p);
                }
                """.AssertReplace("Marshal.FreeHGlobal(this.buffer);", call);

            RoslynAssert.Valid(new DisposeMethodAnalyzer(), code);
        }

        [TestCase("Marshal.FreeHGlobal(this.buffer);")]
        [TestCase("NativeMethods.LocalFree(this.buffer);")]
        public static void FinalizerCallsHelperThatCallsStaticMethod(string call)
        {
            var code = """
                namespace N;

                using System;
                using System.Runtime.InteropServices;

                public class C
                {
                    private IntPtr buffer = Marshal.AllocHGlobal(16);

                    ~C()
                    {
                        this.Free();
                    }

                    private void Free()
                    {
                        Marshal.FreeHGlobal(this.buffer);
                        this.buffer = IntPtr.Zero;
                    }
                }

                internal static class NativeMethods
                {
                    [DllImport("kernel32.dll")]
                    internal static extern IntPtr LocalFree(IntPtr hMem);
                }
                """.AssertReplace("Marshal.FreeHGlobal(this.buffer);", call);

            RoslynAssert.Valid(new FinalizerAnalyzer(), code);
        }
    }
}
