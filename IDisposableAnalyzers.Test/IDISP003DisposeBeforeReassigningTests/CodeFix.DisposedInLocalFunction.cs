namespace IDisposableAnalyzers.Test.IDISP003DisposeBeforeReassigningTests;

using Gu.Roslyn.Asserts;
using Microsoft.CodeAnalysis;
using NUnit.Framework;

internal static partial class CodeFix
{
    internal static class DisposedInLocalFunction
    {
        private static readonly Settings ConsoleApplication = Settings.Default.WithCompilationOptions(x => x.WithOutputKind(OutputKind.ConsoleApplication));

        [Test]
        public static void TopLevelLocalFunctionNotCalled()
        {
            var before = """
                using System;
                using System.IO;

                var stream = File.OpenRead("a");
                void Close() => stream.Dispose();
                GC.KeepAlive((Action)Close);
                ↓stream = File.OpenRead("b");
                stream.Dispose();
                """;

            var after = """
                using System;
                using System.IO;

                var stream = File.OpenRead("a");
                void Close() => stream.Dispose();
                GC.KeepAlive((Action)Close);
                stream?.Dispose();
                stream = File.OpenRead("b");
                stream.Dispose();
                """;

            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after, settings: ConsoleApplication);
        }

        [Test]
        public static void MethodLocalFunctionNotCalled()
        {
            var before = """
                namespace N
                {
                    using System;
                    using System.IO;

                    public static class C
                    {
                        public static void M()
                        {
                            var stream = File.OpenRead("a");
                            void Close() => stream.Dispose();
                            GC.KeepAlive((Action)Close);
                            ↓stream = File.OpenRead("b");
                            stream.Dispose();
                        }
                    }
                }
                """;

            var after = """
                namespace N
                {
                    using System;
                    using System.IO;

                    public static class C
                    {
                        public static void M()
                        {
                            var stream = File.OpenRead("a");
                            void Close() => stream.Dispose();
                            GC.KeepAlive((Action)Close);
                            stream?.Dispose();
                            stream = File.OpenRead("b");
                            stream.Dispose();
                        }
                    }
                }
                """;

            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
        }
    }
}
