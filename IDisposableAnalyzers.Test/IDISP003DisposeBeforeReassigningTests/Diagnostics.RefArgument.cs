namespace IDisposableAnalyzers.Test.IDISP003DisposeBeforeReassigningTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    private const string RefArgumentCode = """
        namespace N;

        using System;
        using System.IO;

        public class C : IDisposable
        {
            private FileStream? stream = File.OpenRead("file.txt");

            public void M(string path)
            {
                STATEMENTS
            }

            public void Dispose() => this.stream?.Dispose();

            protected virtual void Virtual(ref FileStream? value)
            {
            }

            private static void Helper(ref FileStream? value)
            {
                BODY
            }

            private static void Open(ref FileStream? value) => value = File.OpenRead(string.Empty);
        }
        """;

    private const string SwapCode = """
        namespace N;

        using System;
        using System.Collections.Generic;
        using System.IO;

        public sealed class C : IDisposable
        {
            private readonly List<object?> list = new();
            private FileStream? stream = File.OpenRead("file.txt");

            public void M(string path)
            {
                STATEMENTS
                this.list.Clear();
            }

            public void Dispose() => this.stream?.Dispose();

            private static T Swap<T>(ref T location, T value)
            {
                var old = location;
                location = value;
                return old;
            }

            private static T SwapAssigned<T>(ref T location, T value)
            {
                T old;
                old = location;
                location = value;
                return old;
            }

            private static T SwapNested<T>(ref T location, T value) => Swap(ref location, value);

            private static T Exchange<T>(ref T location, T value)
                where T : class?
            {
                return System.Threading.Interlocked.Exchange(ref location, value);
            }

            private static void Set<T>(ref T location, T value)
            {
                Swap(ref location, value);
            }

            private static void SetExpression<T>(ref T location, T value) => Swap(ref location, value);

            private static FileStream? Renew(ref FileStream? location, FileStream? value)
            {
                location?.Dispose();
                location = value;
                return location;
            }

            private static FileStream? Release(ref FileStream? location, FileStream? value)
            {
                var old = location;
                location = value;
                old?.Dispose();
                return old;
            }

            private static FileStream? Store(ref FileStream? location, FileStream? value, List<object?> list)
            {
                var old = location;
                location = value;
                list.Add(old);
                return old;
            }
        }
        """;

    // The method loses the previous value.
    [TestCase("value = null;")]
    [TestCase("value = File.OpenRead(string.Empty);")]
    [TestCase("value = File.OpenRead(string.Empty); value.Dispose();")]
    [TestCase("if (value is not null) { value = null; }")]
    [TestCase("Open(ref value);")]
    [TestCase("System.Threading.Interlocked.Exchange(ref value, null);")]
    [TestCase("_ = System.Threading.Interlocked.Exchange(ref value, null);")]
    [TestCase("(value, _) = (null, 1);")]
    [TestCase("ref var alias = ref value; alias = null;")]
    public static void PreviousValueOfRefArgumentLost(string body)
    {
        var code = RefArgumentCode.AssertReplace("STATEMENTS", "Helper(↓ref this.stream);")
                                  .AssertReplace("BODY", body);

        RoslynAssert.Diagnostics(new ArgumentAnalyzer(), ExpectedDiagnostic, code);
    }

    // An override can assign the parameter.
    [Test]
    public static void RefArgumentOfVirtualMethod()
    {
        var code = RefArgumentCode.AssertReplace("STATEMENTS", "this.Virtual(↓ref this.stream);")
                                  .AssertReplace("BODY", string.Empty);

        RoslynAssert.Diagnostics(new ArgumentAnalyzer(), ExpectedDiagnostic, code);
    }

    // The argument holds a value after the call.
    [TestCase("value?.ReadByte();")]
    [TestCase("value?.Dispose(); value = File.OpenRead(string.Empty);")]
    [TestCase("value ??= File.OpenRead(string.Empty);")]
    public static void AssignedAfterRefArgumentHoldsValue(string body)
    {
        var code = RefArgumentCode.AssertReplace("STATEMENTS", "Helper(ref this.stream); ↓this.stream = File.OpenRead(path);")
                                  .AssertReplace("BODY", body);

        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
    }

    [TestCase("Helper(ref this.stream); Open(ref this.stream); ↓this.stream = null;")]
    [TestCase("Helper(ref this.stream); this.stream = File.OpenRead(path); ↓this.stream = null;")]
    [TestCase("↓this.stream = null; Helper(ref this.stream);")]
    public static void AssignedAgainAfterRefArgumentIsReleased(string statements)
    {
        var code = RefArgumentCode.AssertReplace("STATEMENTS", statements)
                                  .AssertReplace("BODY", "value?.Dispose(); value = null;");

        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
    }

    [TestCase("var old = System.Threading.Volatile.Read(ref this.stream); ↓this.stream = null; old?.Flush();")]
    [TestCase("↓this.stream = null; var old = System.Threading.Volatile.Read(ref this.stream); old?.Dispose();")]
    public static void VolatileReadNotDisposed(string statements)
    {
        var code = RefArgumentCode.AssertReplace("STATEMENTS", statements)
                                  .AssertReplace("BODY", "value?.ReadByte();");

        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
    }

    // The method returns the previous value, which is lost when its result is not used.
    [TestCase("Swap(↓ref this.stream, File.OpenRead(path));")]
    [TestCase("_ = Swap(↓ref this.stream, File.OpenRead(path));")]
    [TestCase("Swap(↓ref this.stream, null);")]
    [TestCase("SwapAssigned(↓ref this.stream, File.OpenRead(path));")]
    [TestCase("SwapNested(↓ref this.stream, File.OpenRead(path));")]
    [TestCase("Exchange(↓ref this.stream, File.OpenRead(path));")]
    [TestCase("Set(↓ref this.stream, File.OpenRead(path));")]
    [TestCase("SetExpression(↓ref this.stream, File.OpenRead(path));")]
    public static void PreviousValueReturnedByMethodIsDiscarded(string statement)
    {
        var code = SwapCode.AssertReplace("STATEMENTS", statement);

        RoslynAssert.Diagnostics(new ArgumentAnalyzer(), ExpectedDiagnostic, code);
    }
}
