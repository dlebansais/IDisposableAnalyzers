namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using NUnit.Framework;

internal static partial class CodeFix
{
    internal static class ReassignedOrReadAfter
    {
        private static readonly DiagnosticAnalyzer ArgumentAnalyzer = new ArgumentAnalyzer();
        private static readonly DiagnosticAnalyzer AssignmentAnalyzer = new AssignmentAnalyzer();
        private static readonly DiagnosticAnalyzer LocalDeclarationAnalyzer = new LocalDeclarationAnalyzer();
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP001DisposeCreated);
        private static readonly AddUsingFix Fix = new();

        [Test]
        public static void NoFixWhenAssignedInTryAndReadAfter()
        {
            var code = """
                namespace N
                {
                    using System.IO;

                    public static class C
                    {
                        public static int M(string path)
                        {
                            Stream stream;
                            try
                            {
                                ↓stream = File.OpenRead(path);
                            }
                            catch (IOException)
                            {
                                return -1;
                            }

                            return stream.ReadByte();
                        }

                        private static bool TryOpen(string path, out Stream stream)
                        {
                            stream = File.OpenRead(path);
                            return true;
                        }

                        private static void Replace(ref Stream stream)
                        {
                        }
                    }
                }
                """;

            RoslynAssert.NoFix(AssignmentAnalyzer, Fix, ExpectedDiagnostic, code);
        }

        [Test]
        public static void NoFixWhenAssignedInIfAndReadAfter()
        {
            var code = """
                namespace N
                {
                    using System.IO;

                    public static class C
                    {
                        public static int M(bool create)
                        {
                            Stream? stream = null;
                            if (create)
                            {
                                ↓stream = new MemoryStream();
                            }

                            return stream?.ReadByte() ?? -1;
                        }

                        private static bool TryOpen(string path, out Stream stream)
                        {
                            stream = File.OpenRead(path);
                            return true;
                        }

                        private static void Replace(ref Stream stream)
                        {
                        }
                    }
                }
                """;

            RoslynAssert.NoFix(AssignmentAnalyzer, Fix, ExpectedDiagnostic, code);
        }

        [Test]
        public static void NoFixWhenAssignedInElseAndReadAfter()
        {
            var code = """
                namespace N
                {
                    using System.IO;

                    public static class C
                    {
                        public static int M(bool b, Stream other)
                        {
                            Stream stream;
                            if (b)
                            {
                                stream = other;
                            }
                            else
                            {
                                ↓stream = new FileStream("b", FileMode.Open);
                            }

                            return stream.ReadByte();
                        }

                        private static bool TryOpen(string path, out Stream stream)
                        {
                            stream = File.OpenRead(path);
                            return true;
                        }

                        private static void Replace(ref Stream stream)
                        {
                        }
                    }
                }
                """;

            RoslynAssert.NoFix(AssignmentAnalyzer, Fix, ExpectedDiagnostic, code);
        }

        [Test]
        public static void NoFixWhenReadInNextIteration()
        {
            var code = """
                namespace N
                {
                    using System;
                    using System.IO;

                    public static class C
                    {
                        public static void M(int n)
                        {
                            Stream? stream = null;
                            for (var i = 0; i < n; i++)
                            {
                                Console.WriteLine(stream?.Length);
                                ↓stream = File.OpenRead(string.Empty);
                            }
                        }

                        private static bool TryOpen(string path, out Stream stream)
                        {
                            stream = File.OpenRead(path);
                            return true;
                        }

                        private static void Replace(ref Stream stream)
                        {
                        }
                    }
                }
                """;

            RoslynAssert.NoFix(AssignmentAnalyzer, Fix, ExpectedDiagnostic, code);
        }

        [Test]
        public static void NoFixWhenReadInLambdaDeclaredOutside()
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
                            Stream? stream = null;
                            Func<long?> length = () => stream?.Length;
                            if (b)
                            {
                                ↓stream = File.OpenRead(string.Empty);
                            }

                            Console.WriteLine(length());
                        }

                        private static bool TryOpen(string path, out Stream stream)
                        {
                            stream = File.OpenRead(path);
                            return true;
                        }

                        private static void Replace(ref Stream stream)
                        {
                        }
                    }
                }
                """;

            RoslynAssert.NoFix(AssignmentAnalyzer, Fix, ExpectedDiagnostic, code);
        }

        [Test]
        public static void NoFixWhenAssignedInLambdaAndReadOutside()
        {
            var code = """
                namespace N
                {
                    using System;
                    using System.IO;

                    public static class C
                    {
                        public static void M()
                        {
                            Stream? stream = null;
                            Action open = () =>
                            {
                                ↓stream = File.OpenRead(string.Empty);
                            };
                            open();
                            Console.WriteLine(stream?.Length);
                        }

                        private static bool TryOpen(string path, out Stream stream)
                        {
                            stream = File.OpenRead(path);
                            return true;
                        }

                        private static void Replace(ref Stream stream)
                        {
                        }
                    }
                }
                """;

            RoslynAssert.NoFix(AssignmentAnalyzer, Fix, ExpectedDiagnostic, code);
        }

        [Test]
        public static void AssignedAndReadInBranch()
        {
            var before = """
                namespace N
                {
                    using System.IO;

                    public static class C
                    {
                        public static long M(bool b)
                        {
                            Stream stream;
                            if (b)
                            {
                                ↓stream = File.OpenRead(string.Empty);
                                return stream.Length;
                            }
                            else
                            {
                                stream = Stream.Null;
                                return stream.Length;
                            }
                        }

                        private static bool TryOpen(string path, out Stream stream)
                        {
                            stream = File.OpenRead(path);
                            return true;
                        }

                        private static void Replace(ref Stream stream)
                        {
                        }
                    }
                }
                """;

            var after = """
                namespace N
                {
                    using System.IO;

                    public static class C
                    {
                        public static long M(bool b)
                        {
                            Stream stream;
                            if (b)
                            {
                                using (stream = File.OpenRead(string.Empty))
                                {
                                    return stream.Length;
                                }
                            }
                            else
                            {
                                stream = Stream.Null;
                                return stream.Length;
                            }
                        }

                        private static bool TryOpen(string path, out Stream stream)
                        {
                            stream = File.OpenRead(path);
                            return true;
                        }

                        private static void Replace(ref Stream stream)
                        {
                        }
                    }
                }
                """;

            RoslynAssert.CodeFix(AssignmentAnalyzer, Fix, ExpectedDiagnostic, before, after);
        }

        [Test]
        public static void AssignedInTryAndReadInTry()
        {
            var before = """
                namespace N
                {
                    using System;
                    using System.IO;

                    public static class C
                    {
                        public static long M(string path)
                        {
                            Stream stream;
                            try
                            {
                                ↓stream = File.OpenRead(path);
                                Action print = () => Console.WriteLine(stream.Length);
                                print();
                                return stream.Length;
                            }
                            catch (IOException)
                            {
                                return -1;
                            }
                        }

                        private static bool TryOpen(string path, out Stream stream)
                        {
                            stream = File.OpenRead(path);
                            return true;
                        }

                        private static void Replace(ref Stream stream)
                        {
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
                        public static long M(string path)
                        {
                            Stream stream;
                            try
                            {
                                using (stream = File.OpenRead(path))
                                {
                                    Action print = () => Console.WriteLine(stream.Length);
                                    print();
                                    return stream.Length;
                                }
                            }
                            catch (IOException)
                            {
                                return -1;
                            }
                        }

                        private static bool TryOpen(string path, out Stream stream)
                        {
                            stream = File.OpenRead(path);
                            return true;
                        }

                        private static void Replace(ref Stream stream)
                        {
                        }
                    }
                }
                """;

            RoslynAssert.CodeFix(AssignmentAnalyzer, Fix, ExpectedDiagnostic, before, after);
        }

        [Test]
        public static void NoFixWhenDeclaredLocalIsAssignedAgain()
        {
            var code = """
                namespace N
                {
                    using System;
                    using System.IO;

                    public static class C
                    {
                        public static void M(string a, string b)
                        {
                            ↓FileStream stream = File.OpenRead(a);
                            Console.WriteLine(stream.Length);
                            stream = File.OpenRead(b);
                            Console.WriteLine(stream.Length);
                        }

                        private static bool TryOpen(string path, out Stream stream)
                        {
                            stream = File.OpenRead(path);
                            return true;
                        }

                        private static void Replace(ref Stream stream)
                        {
                        }
                    }
                }
                """;

            RoslynAssert.NoFix(LocalDeclarationAnalyzer, Fix, ExpectedDiagnostic, code);
        }

        [Test]
        public static void SecondAssignment()
        {
            var before = """
                namespace N
                {
                    using System;
                    using System.IO;

                    public static class C
                    {
                        public static void M(string a, string b)
                        {
                            FileStream stream = File.OpenRead(a);
                            Console.WriteLine(stream.Length);
                            ↓stream = File.OpenRead(b);
                            Console.WriteLine(stream.Length);
                        }

                        private static bool TryOpen(string path, out Stream stream)
                        {
                            stream = File.OpenRead(path);
                            return true;
                        }

                        private static void Replace(ref Stream stream)
                        {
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
                        public static void M(string a, string b)
                        {
                            FileStream stream = File.OpenRead(a);
                            Console.WriteLine(stream.Length);
                            using (stream = File.OpenRead(b))
                            {
                                Console.WriteLine(stream.Length);
                            }
                        }

                        private static bool TryOpen(string path, out Stream stream)
                        {
                            stream = File.OpenRead(path);
                            return true;
                        }

                        private static void Replace(ref Stream stream)
                        {
                        }
                    }
                }
                """;

            RoslynAssert.CodeFix(AssignmentAnalyzer, Fix, ExpectedDiagnostic, before, after);
        }

        [Test]
        public static void NoFixWhenDeclaredLocalIsWrapped()
        {
            var code = """
                namespace N
                {
                    using System.IO;
                    using System.IO.Compression;

                    public static class C
                    {
                        public static void M(string path, bool zip)
                        {
                            ↓Stream stream = File.OpenRead(path);
                            if (zip)
                            {
                                stream = new GZipStream(stream, CompressionMode.Decompress);
                            }

                            stream.ReadByte();
                        }

                        private static bool TryOpen(string path, out Stream stream)
                        {
                            stream = File.OpenRead(path);
                            return true;
                        }

                        private static void Replace(ref Stream stream)
                        {
                        }
                    }
                }
                """;

            RoslynAssert.NoFix(LocalDeclarationAnalyzer, Fix, ExpectedDiagnostic, code);
        }

        [TestCase("Replace(ref stream);")]
        [TestCase("TryOpen(string.Empty, out stream);")]
        [TestCase("(stream, _) = (Stream.Null, 1);")]
        [TestCase("Action action = () => stream = Stream.Null;")]
        [TestCase("ref var reference = ref stream;")]
        public static void NoFixWhenDeclaredLocalIsWritten(string statement)
        {
            var code = """
                namespace N
                {
                    using System;
                    using System.IO;

                    public static class C
                    {
                        public static void M(string path)
                        {
                            ↓Stream stream = File.OpenRead(path);
                            Console.WriteLine(stream.Length);
                            Replace(ref stream);
                        }

                        private static bool TryOpen(string path, out Stream stream)
                        {
                            stream = File.OpenRead(path);
                            return true;
                        }

                        private static void Replace(ref Stream stream)
                        {
                        }
                    }
                }
                """.AssertReplace("Replace(ref stream);", statement);

            RoslynAssert.NoFix(LocalDeclarationAnalyzer, Fix, ExpectedDiagnostic, code);
        }

        [Test]
        public static void NoFixInSwitchSectionWhenDeclaredLocalIsAssignedAgain()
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
                                    ↓Stream stream = File.OpenRead(string.Empty);
                                    Console.WriteLine(stream.Length);
                                    stream = Stream.Null;
                                    break;
                            }
                        }

                        private static bool TryOpen(string path, out Stream stream)
                        {
                            stream = File.OpenRead(path);
                            return true;
                        }

                        private static void Replace(ref Stream stream)
                        {
                        }
                    }
                }
                """;

            RoslynAssert.NoFix(LocalDeclarationAnalyzer, Fix, ExpectedDiagnostic, code);
        }

        [Test]
        public static void MethodOfStructLocal()
        {
            var before = """
                namespace N
                {
                    using System;
                    using System.IO;
                    using System.Threading;

                    public static class C
                    {
                        public static void M(CancellationToken token)
                        {
                            ↓var registration = token.Register(() => { });
                            if (registration.Unregister())
                            {
                                Console.WriteLine(registration.Token);
                            }
                        }

                        private static bool TryOpen(string path, out Stream stream)
                        {
                            stream = File.OpenRead(path);
                            return true;
                        }

                        private static void Replace(ref Stream stream)
                        {
                        }
                    }
                }
                """;

            var after = """
                namespace N
                {
                    using System;
                    using System.IO;
                    using System.Threading;

                    public static class C
                    {
                        public static void M(CancellationToken token)
                        {
                            using var registration = token.Register(() => { });
                            if (registration.Unregister())
                            {
                                Console.WriteLine(registration.Token);
                            }
                        }

                        private static bool TryOpen(string path, out Stream stream)
                        {
                            stream = File.OpenRead(path);
                            return true;
                        }

                        private static void Replace(ref Stream stream)
                        {
                        }
                    }
                }
                """;

            RoslynAssert.CodeFix(LocalDeclarationAnalyzer, Fix, ExpectedDiagnostic, before, after, fixTitle: "using");
        }

        [Test]
        public static void NoFixWhenOutLocalIsReadAfterIf()
        {
            var code = """
                namespace N
                {
                    using System;
                    using System.IO;

                    public static class C
                    {
                        public static int M(string path)
                        {
                            if (TryOpen(path, ↓out var stream))
                            {
                                Console.WriteLine(stream.Length);
                            }

                            return stream.ReadByte();
                        }

                        private static bool TryOpen(string path, out Stream stream)
                        {
                            stream = File.OpenRead(path);
                            return true;
                        }

                        private static void Replace(ref Stream stream)
                        {
                        }
                    }
                }
                """;

            RoslynAssert.NoFix(ArgumentAnalyzer, Fix, ExpectedDiagnostic, code);
        }

        [Test]
        public static void NoFixWhenOutLocalIsAssignedInIfBlock()
        {
            var code = """
                namespace N
                {
                    using System;
                    using System.IO;

                    public static class C
                    {
                        public static void M(string path)
                        {
                            if (TryOpen(path, ↓out var stream))
                            {
                                Console.WriteLine(stream.Length);
                                stream = new MemoryStream();
                            }
                        }

                        private static bool TryOpen(string path, out Stream stream)
                        {
                            stream = File.OpenRead(path);
                            return true;
                        }

                        private static void Replace(ref Stream stream)
                        {
                        }
                    }
                }
                """;

            RoslynAssert.NoFix(ArgumentAnalyzer, Fix, ExpectedDiagnostic, code);
        }

        [Test]
        public static void OutLocalReadAfterIfThatReturns()
        {
            var before = """
                namespace N
                {
                    using System;
                    using System.IO;

                    public static class C
                    {
                        public static long M(string path)
                        {
                            if (TryOpen(path, ↓out var stream))
                            {
                                return stream.Length;
                            }

                            Console.WriteLine(stream);
                            return -1;
                        }

                        private static bool TryOpen(string path, out Stream stream)
                        {
                            stream = File.OpenRead(path);
                            return true;
                        }

                        private static void Replace(ref Stream stream)
                        {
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
                        public static long M(string path)
                        {
                            if (TryOpen(path, out var stream))
                            {
                                using (stream)
                                {
                                    return stream.Length;
                                }
                            }

                            Console.WriteLine(stream);
                            return -1;
                        }

                        private static bool TryOpen(string path, out Stream stream)
                        {
                            stream = File.OpenRead(path);
                            return true;
                        }

                        private static void Replace(ref Stream stream)
                        {
                        }
                    }
                }
                """;

            RoslynAssert.CodeFix(ArgumentAnalyzer, Fix, ExpectedDiagnostic, before, after);
        }

        [Test]
        public static void NoFixWhenTopLevelLocalIsAssignedAgain()
        {
            var code = """
                using System.IO;

                ↓Stream stream = File.OpenRead("a.txt");
                System.Console.WriteLine(stream.Length);
                stream = Stream.Null;
                System.Console.WriteLine(stream.Length);
                """;

            RoslynAssert.NoFix(LocalDeclarationAnalyzer, Fix, ExpectedDiagnostic, code, settings: Settings.Default.WithCompilationOptions(x => x.WithOutputKind(OutputKind.ConsoleApplication)));
        }

        [Test]
        public static void TopLevelAssignment()
        {
            var before = """
                using System.IO;

                Stream stream;

                ↓stream = File.OpenRead("a.txt");
                System.Console.WriteLine(stream.Length);
                """;

            var after = """
                using System.IO;

                Stream stream;

                using (stream = File.OpenRead("a.txt"))
                {
                    System.Console.WriteLine(stream.Length);
                }
                """;

            RoslynAssert.CodeFix(AssignmentAnalyzer, Fix, ExpectedDiagnostic, before, after, settings: Settings.Default.WithCompilationOptions(x => x.WithOutputKind(OutputKind.ConsoleApplication)));
        }
    }
}
