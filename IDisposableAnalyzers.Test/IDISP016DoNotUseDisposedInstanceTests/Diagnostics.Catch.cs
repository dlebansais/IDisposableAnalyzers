namespace IDisposableAnalyzers.Test.IDISP016DoNotUseDisposedInstanceTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    internal static class Catch
    {
        private static readonly DisposeCallAnalyzer Analyzer = new();
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP016DoNotUseDisposedInstance);

        [TestCase("stream = null; try { stream = File.OpenRead(fileName); ↓stream.Dispose(); File.Delete(fileName); } catch (IOException) { stream?.ReadByte(); } return null;")]
        [TestCase("stream = null; try { stream = File.OpenRead(fileName); if (flag) { ↓stream.Dispose(); throw new IOException(); } } catch (IOException) { stream?.ReadByte(); } return null;")]
        [TestCase("stream = null; try { stream = File.OpenRead(fileName); if (flag) { ↓stream.Dispose(); } File.Delete(fileName); } catch (IOException) { stream?.ReadByte(); } return null;")]
        [TestCase("stream = null; try { stream = File.OpenRead(fileName); if (flag) { ↓stream.Dispose(); return File.OpenRead(fileName); } } catch (IOException) { stream?.ReadByte(); } return null;")]
        [TestCase("foreach (var c in fileName) { try { File.Delete(fileName); if (flag) { ↓stream.Dispose(); } } catch (IOException) { stream.ReadByte(); } } return null;")]
        [TestCase("foreach (var c in fileName) { try { File.Delete(fileName); if (flag) { ↓stream.Dispose(); continue; } } catch (IOException) { stream.ReadByte(); } } return null;")]
        public static void UsedInCatchAfterExceptionThatFollowsDispose(string statements)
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

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }

        [TestCase("stream = null; try { stream = File.OpenRead(fileName); ↓stream.Dispose(); } catch (IOException) { System.Console.WriteLine(); } stream?.ReadByte(); return null;")]
        [TestCase("stream = null; try { stream = File.OpenRead(fileName); ↓stream.Dispose(); } catch (IOException) { System.Console.WriteLine(); } stream?.Dispose(); return null;")]
        [TestCase("try { ↓stream.Dispose(); } finally { stream.ReadByte(); } return null;")]
        [TestCase("try { stream.ReadByte(); } catch (IOException) { ↓stream.Dispose(); stream.Dispose(); } return null;")]
        public static void UsedAfterTry(string statements)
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

            RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
        }
    }
}
