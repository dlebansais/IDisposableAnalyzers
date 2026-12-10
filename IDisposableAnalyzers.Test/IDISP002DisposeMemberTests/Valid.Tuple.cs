namespace IDisposableAnalyzers.Test.IDISP002DisposeMemberTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid
{
    internal static class TupleMember
    {
        [TestCase("(FileStream, FileStream)", "(File.OpenRead(file), File.OpenRead(file))", "this.pair.Item1.Dispose(); this.pair.Item2.Dispose();")]
        [TestCase("(FileStream, FileStream)", "(File.OpenRead(file), File.OpenRead(file))", "pair.Item1?.Dispose(); pair.Item2?.Dispose();")]
        [TestCase("(FileStream, FileStream)", "(File.OpenRead(file), File.OpenRead(file))", "(this.pair.Item1 as IDisposable)?.Dispose(); (this.pair.Item2 as IDisposable)?.Dispose();")]
        [TestCase("(FileStream A, FileStream B)", "(File.OpenRead(file), File.OpenRead(file))", "this.pair.A.Dispose(); this.pair.B?.Dispose();")]
        [TestCase("(FileStream A, FileStream B)", "(File.OpenRead(file), File.OpenRead(file))", "this.pair.Item1.Dispose(); this.pair.B.Dispose();")]
        [TestCase("(FileStream, int)", "(File.OpenRead(file), 1)", "this.pair.Item1.Dispose();")]
        [TestCase("(int, FileStream)", "(1, File.OpenRead(file))", "this.pair.Item2.Dispose();")]
        [TestCase("(object, int)", "(File.OpenRead(file), 1)", "(this.pair.Item1 as IDisposable)?.Dispose();")]
        [TestCase("(FileStream, string)", "(File.OpenRead(file), file)", "this.pair.Item1.Dispose();")]
        [TestCase("Tuple<FileStream, FileStream>", "Tuple.Create(File.OpenRead(file), File.OpenRead(file))", "this.pair.Item1.Dispose(); this.pair.Item2.Dispose();")]
        [TestCase("Tuple<FileStream, FileStream>", "new Tuple<FileStream, FileStream>(File.OpenRead(file), File.OpenRead(file))", "this.pair.Item1.Dispose(); (this.pair.Item2 as IDisposable)?.Dispose();")]
        [TestCase("Tuple<FileStream, int>", "Tuple.Create(File.OpenRead(file), 1)", "this.pair.Item1.Dispose();")]
        public static void FieldAssignedInConstructor(string type, string expression, string statements)
        {
            var code = @"
namespace N
{
    using System;
    using System.IO;

    public sealed class C : IDisposable
    {
        private readonly (FileStream, FileStream) pair;

        public C(string file)
        {
            this.pair = (File.OpenRead(file), File.OpenRead(file));
        }

        public void Dispose()
        {
            // statements
        }
    }
}".AssertReplace("(FileStream, FileStream)", type)
  .AssertReplace("(File.OpenRead(file), File.OpenRead(file))", expression)
  .AssertReplace("// statements", statements);

            RoslynAssert.Valid(Analyzer, code);
        }

        [TestCase("(FileStream, FileStream)", "(File.OpenRead(string.Empty), File.OpenRead(string.Empty))", "this.Pair.Item1.Dispose(); this.Pair.Item2.Dispose();")]
        [TestCase("(FileStream A, FileStream B)", "(File.OpenRead(string.Empty), File.OpenRead(string.Empty))", "this.Pair.A.Dispose(); this.Pair.B.Dispose();")]
        [TestCase("Tuple<FileStream, FileStream>", "Tuple.Create(File.OpenRead(string.Empty), File.OpenRead(string.Empty))", "this.Pair.Item1.Dispose(); this.Pair.Item2.Dispose();")]
        public static void PropertyInitializer(string type, string expression, string statements)
        {
            var code = @"
namespace N
{
    using System;
    using System.IO;

    public sealed class C : IDisposable
    {
        public (FileStream, FileStream) Pair { get; } = (File.OpenRead(string.Empty), File.OpenRead(string.Empty));

        public void Dispose()
        {
            // statements
        }
    }
}".AssertReplace("(FileStream, FileStream)", type)
  .AssertReplace("(File.OpenRead(string.Empty), File.OpenRead(string.Empty))", expression)
  .AssertReplace("// statements", statements);

            RoslynAssert.Valid(Analyzer, code);
        }

        [Test]
        public static void FieldAssignedFromLocal()
        {
            var code = @"
namespace N
{
    using System;
    using System.IO;

    public sealed class C : IDisposable
    {
        private readonly (FileStream, int) pair;

        public C(string file)
        {
            var stream = File.OpenRead(file);
            this.pair = (stream, 1);
        }

        public void Dispose()
        {
            this.pair.Item1.Dispose();
        }
    }
}";

            RoslynAssert.Valid(Analyzer, code);
        }

        [Test]
        public static void DisposeBool()
        {
            var code = @"
namespace N
{
    using System;
    using System.IO;

    public class C : IDisposable
    {
        private readonly (FileStream, FileStream) pair = (File.OpenRead(string.Empty), File.OpenRead(string.Empty));

        public void Dispose()
        {
            this.Dispose(true);
            GC.SuppressFinalize(this);
        }

        protected virtual void Dispose(bool disposing)
        {
            if (disposing)
            {
                this.pair.Item1.Dispose();
                this.pair.Item2.Dispose();
            }
        }
    }
}";

            RoslynAssert.Valid(Analyzer, code);
        }

        [TestCase("(FileStream, FileStream)", "(FileStream, FileStream) pair", "pair")]
        [TestCase("(FileStream, FileStream)", "FileStream stream1, FileStream stream2", "(stream1, stream2)")]
        [TestCase("Tuple<FileStream, FileStream>", "FileStream stream1, FileStream stream2", "Tuple.Create(stream1, stream2)")]
        public static void Injected(string type, string parameters, string expression)
        {
            var code = @"
namespace N
{
    using System;
    using System.IO;

    public sealed class C
    {
        public C(PARAMETERS)
        {
            this.Pair = EXPRESSION;
        }

        public (FileStream, FileStream) Pair { get; }

        public Type M() => typeof(Tuple<,>);
    }
}".AssertReplace("(FileStream, FileStream) Pair", $"{type} Pair")
  .AssertReplace("PARAMETERS", parameters)
  .AssertReplace("EXPRESSION", expression);

            RoslynAssert.Valid(Analyzer, code);
        }

        [TestCase("(int, string)", "(1, file)")]
        [TestCase("System.Tuple<int, string>", "System.Tuple.Create(1, file)")]
        public static void NoDisposableElement(string type, string expression)
        {
            var code = @"
namespace N
{
    public sealed class C
    {
        public C(string file)
        {
            this.Pair = (1, file);
        }

        public (int, string) Pair { get; }
    }
}".AssertReplace("(int, string)", type)
  .AssertReplace("(1, file)", expression);

            RoslynAssert.Valid(Analyzer, code);
        }

        [Test]
        public static void AsyncOnlyElementDisposedInDisposeAsync()
        {
            var asyncOnly = @"
namespace N
{
    using System;
    using System.Threading.Tasks;

    public sealed class AsyncOnly : IAsyncDisposable
    {
        public ValueTask DisposeAsync() => default;
    }
}";

            var code = @"
namespace N
{
    using System;
    using System.IO;
    using System.Threading.Tasks;

    public sealed class C : IDisposable, IAsyncDisposable
    {
        private readonly (FileStream, AsyncOnly) pair = (File.OpenRead(string.Empty), new AsyncOnly());

        public void Dispose()
        {
            this.pair.Item1.Dispose();
        }

        public async ValueTask DisposeAsync()
        {
            await this.pair.Item1.DisposeAsync().ConfigureAwait(false);
            await this.pair.Item2.DisposeAsync().ConfigureAwait(false);
        }
    }
}";

            RoslynAssert.Valid(Analyzer, asyncOnly, code);
        }

        [Test]
        public static void DisposedInTearDown()
        {
            var code = @"
namespace N
{
    using System.IO;
    using NUnit.Framework;

    public class Tests
    {
        private (FileStream, FileStream) pair;

        [SetUp]
        public void SetUp()
        {
            this.pair = (File.OpenRead(string.Empty), File.OpenRead(string.Empty));
        }

        [TearDown]
        public void TearDown()
        {
            this.pair.Item1.Dispose();
            this.pair.Item2.Dispose();
        }
    }
}";

            RoslynAssert.Valid(Analyzer, code);
        }

        [Test]
        public static void OneTimeSetUpDisposedInFixtureDispose()
        {
            var code = @"
namespace N
{
    using System;
    using System.IO;
    using NUnit.Framework;

    public sealed class Tests : IDisposable
    {
        private (FileStream, FileStream) pair;

        [OneTimeSetUp]
        public void OneTimeSetUp()
        {
            this.pair = (File.OpenRead(string.Empty), File.OpenRead(string.Empty));
        }

        public void Dispose()
        {
            this.pair.Item1.Dispose();
            this.pair.Item2.Dispose();
        }
    }
}";

            RoslynAssert.Valid(Analyzer, code);
        }
    }
}
