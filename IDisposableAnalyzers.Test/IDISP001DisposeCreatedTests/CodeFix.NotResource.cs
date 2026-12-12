namespace IDisposableAnalyzers.Test.IDISP001DisposeCreatedTests;

using Gu.Roslyn.Asserts;
using Microsoft.CodeAnalysis.Diagnostics;
using NUnit.Framework;

internal static partial class CodeFix
{
    // The resource of the using statement must be the reported value, and disposable. The other cases are in AddUsingOutParameter and AddUsingAssignment.
    internal static class NotResource
    {
        private static readonly DiagnosticAnalyzer ArgumentAnalyzer = new ArgumentAnalyzer();
        private static readonly DiagnosticAnalyzer AssignmentAnalyzer = new AssignmentAnalyzer();
        private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP001DisposeCreated);
        private static readonly AddUsingFix Fix = new();

        [TestCase("TryOpen(path, ↓out var opened); Console.WriteLine(opened.Length);")]
        [TestCase("_ = TryOpen(path, ↓out var opened); Console.WriteLine(opened.Length);")]
        [TestCase("TryOpen(path, ↓out _);")]
        [TestCase("Open(↓ref stream);")]
        [TestCase("Open(path, ↓out var opened).Dispose(); Console.WriteLine(opened.Length);")]
        [TestCase("var reader = Open(path, ↓out var opened); Console.WriteLine(opened.Length); reader.Dispose();")]
        [TestCase("IDisposable reader; reader = Open(path, ↓out var opened); Console.WriteLine(opened.Length); reader.Dispose();")]
        [TestCase("if (TryOpen(path, ↓out _)) { Console.WriteLine(path); }")]
        [TestCase("if (TryOpenObject(path, ↓out var opened)) { Console.WriteLine(opened); }")]
        public static void NoFixForArgument(string statement)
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
                            Stream? stream = null;
                            path.ToString();
                            Console.WriteLine(stream?.Length);
                        }

                        private static bool TryOpen(string path, out Stream stream)
                        {
                            stream = File.OpenRead(path);
                            return true;
                        }

                        private static bool TryOpenObject(string path, out object stream)
                        {
                            stream = File.OpenRead(path);
                            return true;
                        }

                        private static void Open(ref Stream? stream)
                        {
                            stream = File.OpenRead(string.Empty);
                        }

                        private static IDisposable Subscribe(Action action)
                        {
                            action();
                            return new StringReader(string.Empty);
                        }

                        private static IDisposable Open(string path, out Stream stream)
                        {
                            stream = File.OpenRead(path);
                            return new StringReader(string.Empty);
                        }
                    }
                }
                """.AssertReplace("path.ToString();", statement);

            RoslynAssert.NoFix(ArgumentAnalyzer, Fix, ExpectedDiagnostic, code);
        }

        [TestCase("object created; ↓created = new MemoryStream(); Console.WriteLine(created);")]
        [TestCase("var subscription = Subscribe(() => ↓stream = File.OpenRead(path)); subscription.Dispose();")]
        [TestCase("Subscribe(() => ↓stream = File.OpenRead(path));")]
        public static void NoFixForAssignment(string statement)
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
                            Stream? stream = null;
                            path.ToString();
                            Console.WriteLine(stream?.Length);
                        }

                        private static bool TryOpen(string path, out Stream stream)
                        {
                            stream = File.OpenRead(path);
                            return true;
                        }

                        private static bool TryOpenObject(string path, out object stream)
                        {
                            stream = File.OpenRead(path);
                            return true;
                        }

                        private static void Open(ref Stream? stream)
                        {
                            stream = File.OpenRead(string.Empty);
                        }

                        private static IDisposable Subscribe(Action action)
                        {
                            action();
                            return new StringReader(string.Empty);
                        }

                        private static IDisposable Open(string path, out Stream stream)
                        {
                            stream = File.OpenRead(path);
                            return new StringReader(string.Empty);
                        }
                    }
                }
                """.AssertReplace("path.ToString();", statement);

            RoslynAssert.NoFix(AssignmentAnalyzer, Fix, ExpectedDiagnostic, code);
        }
    }
}
