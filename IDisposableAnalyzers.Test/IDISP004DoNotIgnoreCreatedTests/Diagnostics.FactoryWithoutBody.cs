namespace IDisposableAnalyzers.Test.IDISP004DoNotIgnoreCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    // https://github.com/DotNetAnalyzers/IDisposableAnalyzers/issues/521
    [Test]
    public static void CreatedByInterface()
    {
        var factory = """
            namespace N
            {
                using System;

                public interface IFactory
                {
                    IDisposable Create();
                }
            }
            """;

        var code = """
            namespace N
            {
                public class C
                {
                    public string? M(IFactory factory) => ↓factory.Create().ToString();
                }
            }
            """;
        RoslynAssert.Diagnostics(new CreationAnalyzer(), ExpectedDiagnostic.Create(Descriptors.IDISP004DoNotIgnoreCreated), factory, code);
    }

    [TestCase("IFactory factory", "factory.Create()")]
    [TestCase("IFactory factory", "factory.OpenNamed(string.Empty)")]
    [TestCase("FactoryBase factory", "factory.Create()")]
    public static void ArgumentCreatedByMethodWithoutBody(string parameter, string expression)
    {
        var factory = """
            namespace N
            {
                using System;

                public interface IFactory
                {
                    IDisposable Create();

                    IDisposable OpenNamed(string name);
                }

                public abstract class FactoryBase
                {
                    public abstract IDisposable Create();
                }
            }
            """;

        var code = """
            namespace N
            {
                using System;

                public class C
                {
                    public int M(IFactory factory) => Use(↓EXPRESSION);

                    private static int Use(IDisposable disposable) => disposable.GetHashCode();
                }
            }
            """.AssertReplace("IFactory factory", parameter).AssertReplace("EXPRESSION", expression);
        RoslynAssert.Diagnostics(new CreationAnalyzer(), ExpectedDiagnostic.Create(Descriptors.IDISP004DoNotIgnoreCreated), factory, code);
    }

    [Test]
    public static void CreatedByWrappedInterface()
    {
        var factory = """
            namespace N
            {
                using System;

                public interface IFactory
                {
                    IDisposable Create();
                }
            }
            """;

        var code = """
            namespace N
            {
                using System;

                public class C
                {
                    public void M(IFactory factory)
                    {
                        ↓Start(factory);
                    }

                    private static IDisposable Start(IFactory factory) => factory.Create();
                }
            }
            """;
        RoslynAssert.Diagnostics(new CreationAnalyzer(), ExpectedDiagnostic.Create(Descriptors.IDISP004DoNotIgnoreCreated), factory, code);
    }

    [Test]
    public static void CreatedByExtern()
    {
        var code = """
            namespace N
            {
                using System.Runtime.InteropServices;
                using Microsoft.Win32.SafeHandles;

                public static class C
                {
                    public static void M()
                    {
                        ↓CreateFileW("a");
                    }

                    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
                    private static extern SafeFileHandle CreateFileW(string name);
                }
            }
            """;
        RoslynAssert.Diagnostics(new CreationAnalyzer(), ExpectedDiagnostic.Create(Descriptors.IDISP004DoNotIgnoreCreated), code);
    }
}
