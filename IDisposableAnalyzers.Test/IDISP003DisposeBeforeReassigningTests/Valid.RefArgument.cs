namespace IDisposableAnalyzers.Test.IDISP003DisposeBeforeReassigningTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

// ReSharper disable once UnusedTypeParameter
internal static partial class Valid<T>
{
    private const string RefArgumentCode = """
        namespace N;

        using System;
        using System.IO;

        public sealed class C : IDisposable
        {
            private FileStream? stream = File.OpenRead("file.txt");

            public void M(string path)
            {
                STATEMENTS
            }

            public void Dispose() => this.stream?.Dispose();

            private static void Helper(ref FileStream? value)
            {
                BODY
            }

            private static int ReadIn(in FileStream? value) => value?.ReadByte() ?? 0;

            private static int ReadRefReadonly(ref readonly FileStream? value) => value?.ReadByte() ?? 0;

            private static void Release(ref FileStream? value)
            {
                value?.Dispose();
                value = null;
            }

            private static void Even(ref FileStream? value, int n)
            {
                if (n > 0)
                {
                    Odd(ref value, n - 1);
                }
            }

            private static void Odd(ref FileStream? value, int n)
            {
                if (n > 0)
                {
                    Even(ref value, n - 1);
                }
            }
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

    // The method does not assign the parameter.
    [TestCase("value?.ReadByte();")]
    [TestCase("if (value is { } x) { x.ReadByte(); }")]
    [TestCase("value!.Position = 1;")]
    [TestCase("ReadIn(value);")]
    [TestCase("ReadIn(in value);")]
    [TestCase("ReadRefReadonly(ref value);")]
    [TestCase("System.Threading.Volatile.Read(ref value)?.ReadByte();")]
    [TestCase("Even(ref value, 3);")]
    public static void RefArgumentNotAssigned(string body)
    {
        var code = RefArgumentCode.AssertReplace("STATEMENTS", "Helper(ref this.stream);")
                                  .AssertReplace("BODY", body);

        RoslynAssert.Valid(Analyzer, code);
    }

    // The method keeps the previous value, disposes it or gives it away.
    [TestCase("value ??= File.OpenRead(string.Empty);")]
    [TestCase("if (value is null) { value = File.OpenRead(string.Empty); }")]
    [TestCase("value?.Dispose(); value = File.OpenRead(string.Empty);")]
    [TestCase("if (value != null) { value.Dispose(); value = null; }")]
    [TestCase("using (value) { } value = null;")]
    [TestCase("var old = value; value = null; old?.Dispose();")]
    [TestCase("Release(ref value); value = File.OpenRead(string.Empty);")]
    [TestCase("System.Threading.Interlocked.Exchange(ref value, null)?.Dispose();")]
    public static void RefArgumentPreviousValueDisposed(string body)
    {
        var code = RefArgumentCode.AssertReplace("STATEMENTS", "Helper(ref this.stream);")
                                  .AssertReplace("BODY", body);

        RoslynAssert.Valid(Analyzer, code);
    }

    // The assignment after the call has no previous value to dispose.
    [TestCase("if (value != null) { value.Dispose(); value = null; }")]
    [TestCase("value?.Dispose();")]
    [TestCase("value?.Dispose(); value = default;")]
    [TestCase("var old = value; value = null; old?.Dispose();")]
    [TestCase("System.Threading.Interlocked.Exchange(ref value, null)?.Dispose();")]
    [TestCase("Release(ref value);")]
    public static void AssignedAfterRefArgumentIsReleased(string body)
    {
        var code = RefArgumentCode.AssertReplace("STATEMENTS", "Helper(ref this.stream); this.stream = File.OpenRead(path);")
                                  .AssertReplace("BODY", body);

        RoslynAssert.Valid(Analyzer, code);
    }

    [Test]
    public static void AssignedAfterGenericRelease()
    {
        var code = """
            namespace N;

            using System;
            using System.IO;

            public sealed class C : IDisposable
            {
                private FileStream? stream;

                public void Open(string path)
                {
                    this.Close();
                    this.stream = File.OpenRead(path);
                }

                public void Open(FileInfo file)
                {
                    Disposer.Release(ref this.stream);
                    this.stream = file.OpenRead();
                }

                public void Dispose() => this.Close();

                private void Close() => Disposer.Release(ref this.stream);
            }
            """;

        var disposer = """
            namespace N;

            using System;

            public static class Disposer
            {
                public static void Release<T>(ref T? value)
                    where T : class, IDisposable
                {
                    value?.Dispose();
                    value = null;
                }
            }
            """;

        RoslynAssert.Valid(Analyzer, code, disposer);
    }

    [Test]
    public static void RefArgumentOfStruct()
    {
        var code = """
            namespace N;

            using System;

            public struct S : IDisposable
            {
                public int Sum;

                public void Add(int n) => this.Sum += n;

                public void Dispose()
                {
                }
            }

            public static class C
            {
                public static int M(int[] numbers)
                {
                    var s = new S();
                    foreach (var n in numbers)
                    {
                        Add(ref s, n);
                    }

                    var sum = s.Sum;
                    s.Dispose();
                    return sum;
                }

                private static void Add(ref S s, int n)
                {
                    s.Add(n);
                    s.Sum++;
                }
            }
            """;

        RoslynAssert.Valid(Analyzer, code);
    }

    [TestCase("_ = System.Threading.Volatile.Read(ref this.stream)?.Length;")]
    [TestCase("var old = System.Threading.Volatile.Read(ref this.stream); this.stream = File.OpenRead(path); old?.Dispose();")]
    [TestCase("FileStream? old; old = System.Threading.Volatile.Read(ref this.stream); this.stream = null; old?.Dispose();")]
    [TestCase("if (System.Threading.Volatile.Read(ref this.stream) is { } old) { this.stream = null; old.Dispose(); }")]
    public static void VolatileRead(string statements)
    {
        var code = RefArgumentCode.AssertReplace("STATEMENTS", statements)
                                  .AssertReplace("BODY", "value?.ReadByte();");

        RoslynAssert.Valid(Analyzer, code);
    }

    [TestCase("Swap(ref this.stream, File.OpenRead(path))?.Dispose();")]
    [TestCase("using var old = Swap(ref this.stream, File.OpenRead(path));")]
    [TestCase("this.list.Add(Swap(ref this.stream, File.OpenRead(path)));")]
    [TestCase("SwapNested(ref this.stream, File.OpenRead(path))?.Dispose();")]
    [TestCase("Exchange(ref this.stream, File.OpenRead(path))?.Dispose();")]
    [TestCase("Renew(ref this.stream, File.OpenRead(path));")]
    [TestCase("Release(ref this.stream, File.OpenRead(path));")]
    [TestCase("Store(ref this.stream, File.OpenRead(path), this.list);")]
    public static void PreviousValueReturnedByMethod(string statement)
    {
        var code = SwapCode.AssertReplace("STATEMENTS", statement);

        RoslynAssert.Valid(new ArgumentAnalyzer(), code);
    }
}
