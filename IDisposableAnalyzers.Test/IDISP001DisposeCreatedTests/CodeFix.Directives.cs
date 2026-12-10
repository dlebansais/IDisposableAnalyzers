namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using Microsoft.CodeAnalysis;
using NUnit.Framework;

internal static partial class CodeFix
{
    internal static class Directives
    {
        private static readonly LocalDeclarationAnalyzer Analyzer = new();
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP001DisposeCreated);
        private static readonly AddUsingFix Fix = new();
        private static readonly Settings ConsoleApplication = Settings.Default.WithCompilationOptions(x => x.WithOutputKind(OutputKind.ConsoleApplication));

        [Test]
        public static void AddUsingToEndOfTopLevelStatementsWithRegion()
        {
            var before = """
                using System;
                using System.IO;

                ↓var stream = File.OpenRead("a");
                Console.WriteLine(stream.Length);
                #region done
                Console.WriteLine("done");
                #endregion
                """;

            var after = """
                using System;
                using System.IO;

                using (var stream = File.OpenRead("a"))
                {
                    Console.WriteLine(stream.Length);
                    #region done
                    Console.WriteLine("done");
                    #endregion
                }
                """;

            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after, fixTitle: "Add using to end of block.", settings: ConsoleApplication);
        }

        [Test]
        public static void AddUsingToEndOfBlockWithRegion()
        {
            var before = """
                namespace N
                {
                    using System;
                    using System.IO;

                    public sealed class C
                    {
                        public void M()
                        {
                            ↓var stream = File.OpenRead(string.Empty);
                            Console.WriteLine(stream.Length);
                            #region done
                            Console.WriteLine("done");
                            #endregion
                        }
                    }
                }
                """;

            var after = """
                namespace N
                {
                    using System;
                    using System.IO;

                    public sealed class C
                    {
                        public void M()
                        {
                            using (var stream = File.OpenRead(string.Empty))
                            {
                                Console.WriteLine(stream.Length);
                                #region done
                                Console.WriteLine("done");
                                #endregion
                            }
                        }
                    }
                }
                """;

            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after, fixTitle: "Add using to end of block.");
        }

        [Test]
        public static void AddUsingToEndOfBlockKeepsRegionAroundDeclaration()
        {
            var before = """
                namespace N
                {
                    using System;
                    using System.IO;

                    public sealed class C
                    {
                        public void M()
                        {
                            #region all
                            ↓var stream = File.OpenRead(string.Empty);
                            Console.WriteLine(stream.Length);
                            #endregion
                        }
                    }
                }
                """;

            var after = """
                namespace N
                {
                    using System;
                    using System.IO;

                    public sealed class C
                    {
                        public void M()
                        {
                            #region all
                            using (var stream = File.OpenRead(string.Empty))
                            {
                                Console.WriteLine(stream.Length);
                            }
                            #endregion
                        }
                    }
                }
                """;

            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after, fixTitle: "Add using to end of block.");
        }

        // The formatter indents a #region but moves an #if to the first column.
        [TestCase("#region use", "#endregion", "                #region use")]
        [TestCase("#if true", "#endif", "#if true")]
        public static void AddUsingToEndOfBlockWithDirectiveClosedAfterBlock(string open, string close, string fixedOpen)
        {
            var before = $$"""
                namespace N
                {
                    using System;
                    using System.IO;

                    public static class C
                    {
                        public static void M()
                        {
                            ↓var stream = File.OpenRead(string.Empty);
                            {{open}}
                            Console.WriteLine(stream.Length);
                        }
                        {{close}}
                    }
                }
                """;

            var after = $$"""
                namespace N
                {
                    using System;
                    using System.IO;

                    public static class C
                    {
                        public static void M()
                        {
                            using (var stream = File.OpenRead(string.Empty))
                            {
                {{fixedOpen}}
                                Console.WriteLine(stream.Length);
                            }
                        }
                        {{close}}
                    }
                }
                """;

            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after, fixTitle: "Add using to end of block.");
        }

        [Test]
        public static void AddUsingToEndOfLambdaBlockWithRegionClosedAfterLambda()
        {
            var before = """
                using System;
                using System.IO;

                Action a = () =>
                {
                    ↓var stream = File.OpenRead("a");
                    #region use
                    Console.WriteLine(stream.Length);
                };
                #endregion
                a();
                """;

            var after = """
                using System;
                using System.IO;

                Action a = () =>
                {
                    using (var stream = File.OpenRead("a"))
                    {
                        #region use
                        Console.WriteLine(stream.Length);
                    }
                };
                #endregion
                a();
                """;

            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after, fixTitle: "Add using to end of block.", settings: ConsoleApplication);
        }
    }
}
