namespace IDisposableAnalyzers.Test.IDISP016DoNotUseDisposedInstanceTests;

using Gu.Roslyn.Asserts;
using Microsoft.CodeAnalysis;
using NUnit.Framework;

internal static partial class Valid
{
    internal static class Catch
    {
        private static readonly DisposeCallAnalyzer Analyzer = new();
        private static readonly DiagnosticDescriptor Descriptor = Descriptors.IDISP016DoNotUseDisposedInstance;

        [TestCase("stream = null; try { stream = File.OpenRead(fileName); if (flag) { stream.Dispose(); return null; } return stream; } catch (IOException) { stream?.Dispose(); return null; } ")]
        [TestCase("stream = null; try { stream = File.OpenRead(fileName); if (flag) { stream.Dispose(); return null; } return stream; } catch (IOException) { stream?.ReadByte(); return null; } ")]
        [TestCase("stream = null; try { stream = File.OpenRead(fileName); if (flag) { stream.ReadByte(); } stream.Dispose(); } catch (IOException) { stream?.ReadByte(); } return null;")]
        [TestCase("stream = null; try { stream = File.OpenRead(fileName); if (flag) { stream.Dispose(); } } catch (IOException) { stream?.ReadByte(); } return null;")]
        [TestCase("stream = null; try { stream = File.OpenRead(fileName); switch (fileName) { case \"a\": stream.Dispose(); break; } } catch (IOException) { stream?.ReadByte(); } return null;")]
        [TestCase("foreach (var c in fileName) { var s = File.OpenRead(fileName); try { if (flag) { s.Dispose(); continue; } s.ReadByte(); } catch (IOException) { s.ReadByte(); } } return null;")]
        public static void DisposedBeforeLeavingTry(string statements)
        {
            var code = """
                namespace N
                {
                    using System.IO;

                    public sealed class C
                    {
                        public static FileStream? M(string fileName, bool flag, bool other)
                        {
                            FileStream? stream = File.OpenRead(fileName);
                            STATEMENTS
                        }
                    }
                }
                """.AssertReplace("STATEMENTS", statements);

            RoslynAssert.Valid(Analyzer, Descriptor, code);
        }

        [TestCase("stream = null; try { stream = File.OpenRead(fileName); if (flag) { stream.Dispose(); File.Delete(fileName); return null; } return stream; } catch (IOException) { stream?.Dispose(); return null; } ")]
        [TestCase("stream = null; try { stream = File.OpenRead(fileName); if (flag) { stream.Dispose(); File.Delete(fileName); return null; } return stream; } catch (IOException) { if (stream != null) { stream.Dispose(); } return null; } ")]
        [TestCase("stream = null; try { stream = File.OpenRead(fileName); if (flag) { stream.Dispose(); File.Delete(fileName); return null; } return stream; } catch (IOException) { if (stream is not null) { System.Console.WriteLine(); } return null; } ")]
        [TestCase("stream = null; try { stream = File.OpenRead(fileName); if (flag) { stream.Dispose(); File.Delete(fileName); return null; } return stream; } catch (IOException) { if (stream is null) { throw; } return null; } ")]
        [TestCase("stream = null; try { stream = File.OpenRead(fileName); if (flag) { stream.Dispose(); throw new IOException(); } return stream; } catch (IOException) { stream?.Dispose(); throw; } ")]
        [TestCase("foreach (var c in fileName) { try { if (flag) { stream.Dispose(); continue; } } catch (IOException) { stream.Dispose(); } } return null;")]
        public static void OnlyDisposedOrComparedWithNullInCatch(string statements)
        {
            var code = """
                namespace N
                {
                    using System.IO;

                    public sealed class C
                    {
                        public static FileStream? M(string fileName, bool flag, bool other)
                        {
                            FileStream? stream = File.OpenRead(fileName);
                            STATEMENTS
                        }
                    }
                }
                """.AssertReplace("STATEMENTS", statements);

            RoslynAssert.Valid(Analyzer, Descriptor, code);
        }
    }
}
