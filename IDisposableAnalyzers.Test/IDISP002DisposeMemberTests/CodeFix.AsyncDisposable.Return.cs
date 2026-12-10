namespace IDisposableAnalyzers.Test.IDISP002DisposeMemberTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class CodeFix
{
    internal static partial class AsyncDisposable
    {
        [TestCase("return ValueTask.CompletedTask;")]
        [TestCase("return default;")]
        [TestCase("return default(ValueTask);")]
        [TestCase("return new ValueTask();")]
        public static void FieldInNonAsyncDisposeAsyncReturningCompleted(string statement)
        {
            var before = """
                namespace N;

                using System;
                using System.IO;
                using System.Threading.Tasks;

                public sealed class C : IAsyncDisposable
                {
                    private readonly MemoryStream a = new MemoryStream();
                    ↓private readonly MemoryStream b = new MemoryStream();

                    public ValueTask DisposeAsync()
                    {
                        this.a.Dispose();
                        return ValueTask.CompletedTask;
                    }
                }
                """.AssertReplace("return ValueTask.CompletedTask;", statement);

            var after = """
                namespace N;

                using System;
                using System.IO;
                using System.Threading.Tasks;

                public sealed class C : IAsyncDisposable
                {
                    private readonly MemoryStream a = new MemoryStream();
                    private readonly MemoryStream b = new MemoryStream();

                    public async ValueTask DisposeAsync()
                    {
                        this.a.Dispose();
                        await this.b.DisposeAsync().ConfigureAwait(false);
                    }
                }
                """;

            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
        }

        [TestCase("ValueTask.CompletedTask")]
        [TestCase("default")]
        public static void FieldInExpressionBodiedDisposeAsyncReturningCompleted(string expression)
        {
            var before = """
                namespace N;

                using System;
                using System.IO;
                using System.Threading.Tasks;

                public sealed class C : IAsyncDisposable
                {
                    ↓private readonly MemoryStream b = new MemoryStream();

                    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
                }
                """.AssertReplace("ValueTask.CompletedTask;", $"{expression};");

            var after = """
                namespace N;

                using System;
                using System.IO;
                using System.Threading.Tasks;

                public sealed class C : IAsyncDisposable
                {
                    private readonly MemoryStream b = new MemoryStream();

                    public async ValueTask DisposeAsync()
                    {
                        await this.b.DisposeAsync().ConfigureAwait(false);
                    }
                }
                """;

            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
        }

        [Test]
        public static void NoFixForFieldInNonAsyncDisposeAsyncWithEarlyReturn()
        {
            var code = """
                namespace N;

                using System;
                using System.IO;
                using System.Threading.Tasks;

                public sealed class C : IAsyncDisposable
                {
                    private readonly MemoryStream a = new MemoryStream();
                    ↓private readonly MemoryStream b = new MemoryStream();
                    private bool disposed;

                    public ValueTask DisposeAsync()
                    {
                        if (this.disposed)
                        {
                            return ValueTask.CompletedTask;
                        }

                        this.disposed = true;
                        this.a.Dispose();
                        return ValueTask.CompletedTask;
                    }
                }
                """;

            RoslynAssert.NoFix(Analyzer, Fix, ExpectedDiagnostic, code);
        }

        [TestCase("public ValueTask DisposeAsync()")]
        [TestCase("public async ValueTask DisposeAsync()")]
        public static void NoFixForFieldInDisposeAsyncThrowingExpression(string signature)
        {
            var code = """
                namespace N;

                using System;
                using System.IO;
                using System.Threading.Tasks;

                public sealed class C : IAsyncDisposable
                {
                    ↓private readonly MemoryStream b = new MemoryStream();

                    public ValueTask DisposeAsync() => throw new NotImplementedException();
                }
                """.AssertReplace("public ValueTask DisposeAsync()", signature);

            RoslynAssert.NoFix(Analyzer, Fix, ExpectedDiagnostic, code);
        }

        [Test]
        public static void FieldInExpressionBodiedDisposeAsyncReturningAnotherTask()
        {
            var before = """
                namespace N;

                using System;
                using System.IO;
                using System.Threading.Tasks;

                public sealed class C : IAsyncDisposable
                {
                    private readonly MemoryStream a = new MemoryStream();
                    ↓private readonly MemoryStream b = new MemoryStream();

                    public ValueTask DisposeAsync() => this.a.DisposeAsync();
                }
                """;

            var after = """
                namespace N;

                using System;
                using System.IO;
                using System.Threading.Tasks;

                public sealed class C : IAsyncDisposable
                {
                    private readonly MemoryStream a = new MemoryStream();
                    private readonly MemoryStream b = new MemoryStream();

                    public async ValueTask DisposeAsync()
                    {
                        await this.a.DisposeAsync().ConfigureAwait(false);
                        await this.b.DisposeAsync().ConfigureAwait(false);
                    }
                }
                """;

            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
        }

        [Test]
        public static void FieldInNonAsyncDisposeAsyncReturningAnotherTask()
        {
            var before = """
                namespace N;

                using System;
                using System.IO;
                using System.Threading.Tasks;

                public sealed class C : IAsyncDisposable
                {
                    private readonly MemoryStream a = new MemoryStream();
                    ↓private readonly MemoryStream b = new MemoryStream();
                    private bool disposed;

                    public ValueTask DisposeAsync()
                    {
                        this.disposed = true;
                        return this.disposed ? this.a.DisposeAsync() : default;
                    }
                }
                """;

            var after = """
                namespace N;

                using System;
                using System.IO;
                using System.Threading.Tasks;

                public sealed class C : IAsyncDisposable
                {
                    private readonly MemoryStream a = new MemoryStream();
                    private readonly MemoryStream b = new MemoryStream();
                    private bool disposed;

                    public async ValueTask DisposeAsync()
                    {
                        this.disposed = true;
                        await (this.disposed ? this.a.DisposeAsync() : default).ConfigureAwait(false);
                        await this.b.DisposeAsync().ConfigureAwait(false);
                    }
                }
                """;

            RoslynAssert.CodeFix(Analyzer, Fix, ExpectedDiagnostic, before, after);
        }
    }
}
