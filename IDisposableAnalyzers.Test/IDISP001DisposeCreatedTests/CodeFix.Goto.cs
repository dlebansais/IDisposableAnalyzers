namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using Microsoft.CodeAnalysis;
using NUnit.Framework;

internal static partial class CodeFix
{
    internal static class Goto
    {
        private static readonly LocalDeclarationAnalyzer Analyzer = new();
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP001DisposeCreated);
        private static readonly AddUsingFix Fix = new();
        private static readonly Settings ConsoleApplication = Settings.Default.WithCompilationOptions(x => x.WithOutputKind(OutputKind.ConsoleApplication));

        [Test]
        public static void NoFixWhenGotoTargetsLabelAfterTopLevelDeclaration()
        {
            var code = """
                using System.IO;

                if (args.Length > 0)
                {
                    goto end;
                }

                ↓var stream = File.OpenRead("a.txt");
                System.Console.WriteLine(stream.Length);
                end:
                System.Console.WriteLine("end");
                """;

            RoslynAssert.NoFix(Analyzer, Fix, ExpectedDiagnostic, code, settings: ConsoleApplication);
        }

        [Test]
        public static void NoFixWhenGotoTargetsLabelAfterDeclarationInMethod()
        {
            var code = """
                namespace N
                {
                    using System;
                    using System.IO;

                    public static class C
                    {
                        public static void M(bool b)
                        {
                            if (b)
                            {
                                goto end;
                            }

                            ↓var stream = File.OpenRead(string.Empty);
                            Console.WriteLine(stream.Length);
                            end:
                            Console.WriteLine("end");
                        }
                    }
                }
                """;

            RoslynAssert.NoFix(Analyzer, Fix, ExpectedDiagnostic, code);
        }

        [Test]
        public static void NoFixWhenGotoTargetsLabelAfterDeclarationInSwitchSection()
        {
            var code = """
                namespace N
                {
                    using System;
                    using System.IO;

                    public static class C
                    {
                        public static void M(int i)
                        {
                            switch (i)
                            {
                                case 0:
                                    goto end;
                                case 1:
                                    ↓var stream = File.OpenRead(string.Empty);
                                    Console.WriteLine(stream.Length);
                                    end:
                                    Console.WriteLine("end");
                                    break;
                            }
                        }
                    }
                }
                """;

            RoslynAssert.NoFix(Analyzer, Fix, ExpectedDiagnostic, code);
        }

        [Test]
        public static void AddUsingToEndOfBlockWhenGotoIsAfterDeclaration()
        {
            var before = """
                namespace N
                {
                    using System;
                    using System.IO;

                    public static class C
                    {
                        public static void M(bool b)
                        {
                            ↓var stream = File.OpenRead(string.Empty);
                            if (b)
                            {
                                goto end;
                            }

                            Console.WriteLine(stream.Length);
                        end:
                            Console.WriteLine("end");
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
                        public static void M(bool b)
                        {
                            using (var stream = File.OpenRead(string.Empty))
                            {
                                if (b)
                                {
                                    goto end;
                                }

                                Console.WriteLine(stream.Length);
                            end:
                                Console.WriteLine("end");
                            }
                        }
                    }
                }
                """;

            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after, fixTitle: "Add using to end of block.");
        }
    }
}
