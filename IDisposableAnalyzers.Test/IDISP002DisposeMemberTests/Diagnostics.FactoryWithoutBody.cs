namespace IDisposableAnalyzers.Test.IDISP002DisposeMemberTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    [Test]
    public static void CreatedByExtern()
    {
        var code = """
            namespace N
            {
                using System;
                using System.Runtime.InteropServices;
                using Microsoft.Win32.SafeHandles;

                public sealed class C : IDisposable
                {
                    ↓private readonly SafeFileHandle handle = CreateFileW("a");

                    public bool IsInvalid => this.handle.IsInvalid;

                    public void Dispose()
                    {
                    }

                    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
                    private static extern SafeFileHandle CreateFileW(string name);
                }
            }
            """;
        RoslynAssert.Diagnostics(new FieldAndPropertyDeclarationAnalyzer(), ExpectedDiagnostic.Create(Descriptors.IDISP002DisposeMember), code);
    }
}
