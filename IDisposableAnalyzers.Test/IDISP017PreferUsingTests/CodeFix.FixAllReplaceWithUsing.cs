namespace IDisposableAnalyzers.Test.IDISP017PreferUsingTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class CodeFix
{
    // Fix All applies the fixes of all the diagnostics to the same document, and the statements of one can contain those of another.
    internal static class FixAllReplaceWithUsing
    {
        [Test]
        public static void NestedLocals()
        {
            var before = """
                namespace N
                {
                    using System.IO;

                    public static class C
                    {
                        public static string M(string path)
                        {
                            var stream = File.OpenRead(path);
                            var reader = new StreamReader(stream);
                            var text = reader.ReadToEnd();
                            ↓reader.Dispose();
                            ↓stream.Dispose();
                            return text;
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
                        public static string M(string path)
                        {
                            string text;
                            using (var stream = File.OpenRead(path))
                            {
                                using (var reader = new StreamReader(stream))
                                {
                                    text = reader.ReadToEnd();
                                }
                            }

                            return text;
                        }
                    }
                }
                """;

            RoslynAssert.FixAll(Analyzer, Fix, ExpectedDiagnostic, before, after);
        }

        [Test]
        public static void InnerLocalInNestedBlock()
        {
            var before = """
                namespace N
                {
                    using System.IO;

                    public static class C
                    {
                        public static void M(string path, bool condition)
                        {
                            var a = File.OpenRead(path);
                            if (condition)
                            {
                                var b = File.OpenRead(path);
                                b.ReadByte();
                                ↓b.Dispose();
                            }

                            ↓a.Dispose();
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
                        public static void M(string path, bool condition)
                        {
                            using (var a = File.OpenRead(path))
                            {
                                if (condition)
                                {
                                    using (var b = File.OpenRead(path))
                                    {
                                        b.ReadByte();
                                    }
                                }
                            }
                        }
                    }
                }
                """;

            RoslynAssert.FixAll(Analyzer, Fix, ExpectedDiagnostic, before, after);
        }

        [Test]
        public static void LocalUsedBetweenAndAfterDisposes()
        {
            var before = """
                namespace N
                {
                    using System.IO;

                    public static class C
                    {
                        public static int M(string path)
                        {
                            var a = File.OpenRead(path);
                            var x = a.ReadByte();
                            var b = File.OpenRead(path);
                            var y = b.ReadByte();
                            var z = b.ReadByte();
                            ↓b.Dispose();
                            a.WriteByte((byte)z);
                            ↓a.Dispose();
                            return x + y;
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
                        public static int M(string path)
                        {
                            int x;
                            int y;
                            using (var a = File.OpenRead(path))
                            {
                                x = a.ReadByte();
                                int z;
                                using (var b = File.OpenRead(path))
                                {
                                    y = b.ReadByte();
                                    z = b.ReadByte();
                                }

                                a.WriteByte((byte)z);
                            }

                            return x + y;
                        }
                    }
                }
                """;

            RoslynAssert.FixAll(Analyzer, Fix, ExpectedDiagnostic, before, after);
        }

        [Test]
        public static void SecondLocalDisposedLast()
        {
            var before = """
                namespace N
                {
                    using System.IO;

                    public static class C
                    {
                        public static void M(string path)
                        {
                            var a = File.OpenRead(path);
                            var b = File.OpenRead(path);
                            ↓a.Dispose();
                            ↓b.Dispose();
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
                        public static void M(string path)
                        {
                            FileStream b;
                            using (var a = File.OpenRead(path))
                            {
                                b = File.OpenRead(path);
                            }

                            b.Dispose();
                        }
                    }
                }
                """;

            RoslynAssert.FixAll(Analyzer, Fix, ExpectedDiagnostic, before, after);
        }

        [Test]
        public static void NestedTryFinally()
        {
            var before = """
                namespace N
                {
                    using System.IO;

                    public static class C
                    {
                        public static void M(string path)
                        {
                            var a = File.OpenRead(path);
                            try
                            {
                                var b = File.OpenRead(path);
                                try
                                {
                                    b.ReadByte();
                                }
                                finally
                                {
                                    ↓b.Dispose();
                                }
                            }
                            finally
                            {
                                ↓a.Dispose();
                            }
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
                        public static void M(string path)
                        {
                            using (var a = File.OpenRead(path))
                            {
                                using (var b = File.OpenRead(path))
                                {
                                    b.ReadByte();
                                }
                            }
                        }
                    }
                }
                """;

            RoslynAssert.FixAll(Analyzer, Fix, ExpectedDiagnostic, before, after);
        }

        [Test]
        public static void AssignedInNestedTryFinally()
        {
            var before = """
                namespace N
                {
                    using System.IO;

                    public static class C
                    {
                        public static void M(string path)
                        {
                            FileStream a = null;
                            try
                            {
                                a = File.OpenRead(path);
                                FileStream b = null;
                                try
                                {
                                    b = File.OpenRead(path);
                                    b.ReadByte();
                                }
                                finally
                                {
                                    ↓b.Dispose();
                                }
                            }
                            finally
                            {
                                ↓a.Dispose();
                            }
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
                        public static void M(string path)
                        {
                            using (var a = File.OpenRead(path))
                            {
                                using (var b = File.OpenRead(path))
                                {
                                    b.ReadByte();
                                }
                            }
                        }
                    }
                }
                """;

            RoslynAssert.FixAll(Analyzer, Fix, ExpectedDiagnostic, before, after);
        }

        [Test]
        public static void TryFinallyBetweenDeclarationAndDispose()
        {
            var before = """
                namespace N
                {
                    using System.IO;

                    public static class C
                    {
                        public static void M(string path)
                        {
                            var a = File.OpenRead(path);
                            var b = File.OpenRead(path);
                            try
                            {
                                var c = File.OpenRead(path);
                                c.ReadByte();
                                ↓c.Dispose();
                            }
                            finally
                            {
                                ↓b.Dispose();
                            }

                            ↓a.Dispose();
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
                        public static void M(string path)
                        {
                            using (var a = File.OpenRead(path))
                            {
                                using (var b = File.OpenRead(path))
                                {
                                    using (var c = File.OpenRead(path))
                                    {
                                        c.ReadByte();
                                    }
                                }
                            }
                        }
                    }
                }
                """;

            RoslynAssert.FixAll(Analyzer, Fix, ExpectedDiagnostic, before, after);
        }

        [Test]
        public static void NestedLocalsInSwitchSection()
        {
            var before = """
                namespace N
                {
                    using System.IO;

                    public static class C
                    {
                        public static void M(string path, int i)
                        {
                            switch (i)
                            {
                                case 0:
                                    var stream = File.OpenRead(path);
                                    var reader = new StreamReader(stream);
                                    reader.ReadToEnd();
                                    ↓reader.Dispose();
                                    ↓stream.Dispose();
                                    break;
                            }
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
                        public static void M(string path, int i)
                        {
                            switch (i)
                            {
                                case 0:
                                    using (var stream = File.OpenRead(path))
                                    {
                                        using (var reader = new StreamReader(stream))
                                        {
                                            reader.ReadToEnd();
                                        }
                                    }

                                    break;
                            }
                        }
                    }
                }
                """;

            RoslynAssert.FixAll(Analyzer, Fix, ExpectedDiagnostic, before, after);
        }

        [Test]
        public static void NestedLocalsDisposeAsyncConfigureAwait()
        {
            var before = """
                namespace N
                {
                    using System.IO;
                    using System.Threading.Tasks;

                    public static class C
                    {
                        public static async Task M(string path)
                        {
                            var a = File.OpenRead(path);
                            var b = File.OpenRead(path);
                            b.ReadByte();
                            await ↓b.DisposeAsync().ConfigureAwait(false);
                            await ↓a.DisposeAsync().ConfigureAwait(false);
                        }
                    }
                }
                """;

            var after = """
                namespace N
                {
                    using System.IO;
                    using System.Threading.Tasks;

                    public static class C
                    {
                        public static async Task M(string path)
                        {
                            var a = File.OpenRead(path);
                            await using (a.ConfigureAwait(false))
                            {
                                var b = File.OpenRead(path);
                                await using (b.ConfigureAwait(false))
                                {
                                    b.ReadByte();
                                }
                            }
                        }
                    }
                }
                """;

            RoslynAssert.FixAll(Analyzer, Fix, ExpectedDiagnostic, before, after);
        }
    }
}
