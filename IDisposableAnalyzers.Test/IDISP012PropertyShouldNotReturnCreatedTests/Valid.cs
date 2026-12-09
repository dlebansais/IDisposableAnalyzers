namespace IDisposableAnalyzers.Test.IDISP012PropertyShouldNotReturnCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static class Valid
{
    private static readonly ReturnValueAnalyzer Analyzer = new();

    private const string DisposableCode = @"
namespace N
{
    using System;

    public class Disposable : IDisposable
    {
        public void Dispose()
        {
        }
    }
}";

    [Test]
    public static void PropertyReturning1()
    {
        var code = @"
namespace N
{
    public sealed class C
    {
        public int Value
        {
            get
            {
                return 1;
            }
        }
    }
}";

        RoslynAssert.Valid(Analyzer, code);
    }

    [Test]
    public static void PropertyReturningBoxed1()
    {
        var code = @"
namespace N
{
    public sealed class C
    {
        public object Value
        {
            get
            {
                return 1;
            }
        }
    }
}";

        RoslynAssert.Valid(Analyzer, code);
    }

    [Test]
    public static void PropertyReturning1ExpressionBody()
    {
        var code = @"
namespace N
{
    public sealed class C
    {
        public int Value
        {
            get
            {
                return 1;
            }
        }
    }
}";

        RoslynAssert.Valid(Analyzer, code);
    }

    [Test]
    public static void PropertyReturningNewTimeSpan()
    {
        var code = @"
namespace N
{
    using System;

    public sealed class C
    {
        public TimeSpan Value
        {
            get
            {
                return new TimeSpan(1);
            }
        }
    }
}";

        RoslynAssert.Valid(Analyzer, code);
    }

    [Test]
    public static void PropertyReturningNewTimeSpanExpressionBody()
    {
        var code = @"
namespace N
{
    using System;

    public sealed class C
    {
        public TimeSpan Value => new TimeSpan(1);
    }
}";

        RoslynAssert.Valid(Analyzer, code);
    }

    [Test]
    public static void PropertyReturningBackingFieldExpressionBody()
    {
        var code = @"
namespace N
{
    using System;

    public sealed class C : IDisposable
    {
        private readonly IDisposable disposable = new Disposable();

        public IDisposable Value
        {
            get { return this.disposable; }
        }

        public void Dispose()
        {
            this.disposable.Dispose();
        }
    }
}";

        RoslynAssert.Valid(Analyzer, DisposableCode, code);
    }

    [Test]
    public static void PropertyReturningBackingField()
    {
        var code = @"
namespace N
{
    using System;

    public sealed class C : IDisposable
    {
        private readonly IDisposable disposable = new Disposable();

        public IDisposable Value => this.disposable;

        public void Dispose()
        {
            this.disposable.Dispose();
        }
    }
}";

        RoslynAssert.Valid(Analyzer, DisposableCode, code);
    }

    [Test]
    public static void PropertyReturningBackingFieldFunc()
    {
        var code = @"
namespace N
{
    using System;

    public sealed class C
    {
        private readonly Func<IDisposable> func;

        public C(Func<IDisposable> func)
        {
            this.func = func;
        }

        public IDisposable Disposable => this.func();
    }
}";

        RoslynAssert.Valid(Analyzer, DisposableCode, code);
    }

    [Test]
    public static void PropertyReturningFactoryLambdaExpressionBody()
    {
        var code = @"
namespace N
{
    using System;

    public sealed class C
    {
        public Func<IDisposable> Factory => () => new Disposable();
    }
}";

        RoslynAssert.Valid(Analyzer, DisposableCode, code);
    }

    [Test]
    public static void PropertyReturningFactoryBlockLambdaFromGetter()
    {
        var code = @"
namespace N
{
    using System;

    public sealed class C
    {
        public Func<IDisposable> Factory
        {
            get
            {
                return () =>
                {
                    return new Disposable();
                };
            }
        }
    }
}";

        RoslynAssert.Valid(Analyzer, DisposableCode, code);
    }

    [Test]
    public static void IndexerReturningBackingFieldExpressionBody()
    {
        var code = """
            namespace N
            {
                using System;

                public sealed class C : IDisposable
                {
                    private readonly Disposable[] disposables = [new Disposable()];

                    public IDisposable this[int index] => this.disposables[index];

                    public void Dispose()
                    {
                        foreach (var disposable in this.disposables)
                        {
                            disposable.Dispose();
                        }
                    }
                }
            }
            """;

        RoslynAssert.Valid(Analyzer, DisposableCode, code);
    }

    [Test]
    public static void IndexerReturningFactoryLambdaExpressionBody()
    {
        var code = """
            namespace N
            {
                using System;

                public sealed class C
                {
                    public Func<IDisposable> this[int index] => () => new Disposable();
                }
            }
            """;

        RoslynAssert.Valid(Analyzer, DisposableCode, code);
    }
}
