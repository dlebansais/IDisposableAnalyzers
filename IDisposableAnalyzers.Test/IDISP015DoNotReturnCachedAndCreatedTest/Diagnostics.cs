namespace IDisposableAnalyzers.Test.IDISP015DoNotReturnCachedAndCreatedTest;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static class Diagnostics
{
    private static readonly MethodReturnValuesAnalyzer Analyzer = new();
    private static readonly ExpectedDiagnostic ExpectedDiagnostic = ExpectedDiagnostic.Create(Descriptors.IDISP015DoNotReturnCachedAndCreated);

    private const string DisposableCode = @"
namespace N
{
    using System;

    public class Disposable : IDisposable
    {
        public Disposable(string _)
            : this()
        {
        }

        public Disposable()
        {
        }

        public void Dispose()
        {
        }
    }
}";

    [Test]
    public static void Ternary()
    {
        var code = @"
namespace N
{
    using System;

    public sealed class C
    {
        private readonly IDisposable disposable;

        public C(IDisposable disposable)
        {
            this.disposable = disposable;
        }

        public IDisposable ↓M(bool b) => b ? new Disposable() : this.disposable;
    }
}";
        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, DisposableCode, code);
    }

    [Test]
    public static void NullCoalesce()
    {
        var code = @"
namespace N
{
    using System;

    public sealed class C
    {
        private readonly IDisposable disposable;

        public C(IDisposable disposable)
        {
            this.disposable = disposable;
        }

        public IDisposable ↓P() => this.disposable ?? new Disposable();
    }
}";
        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, DisposableCode, code);
    }

    [Test]
    public static void ReturnFileOpenReadFromUsing()
    {
        var code = @"
namespace N
{
    using System;
    using System.IO;

    public sealed class C
    {
        private readonly IDisposable disposable;

        public C(IDisposable disposable)
        {
            this.disposable = disposable;
        }

        public IDisposable ↓M(bool condition)
        {
            if (condition)
            {
                return this.disposable;
            }

            return File.OpenRead(string.Empty);
        }
    }
}";
        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
    }

    [Test]
    public static void PropertyGetterReturnFileOpenRead()
    {
        var code = @"
namespace N
{
    using System;
    using System.IO;

    public sealed class C
    {
        private readonly IDisposable disposable;
        private readonly bool condition;

        public C(IDisposable disposable, bool condition)
        {
            this.disposable = disposable;
            this.condition = condition;
        }

        public IDisposable P
        {
            ↓get
            {
                if (this.condition)
                {
                    return this.disposable;
                }

                return File.OpenRead(string.Empty);
            }
        }
    }
}";
        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
    }

    [Test]
    public static void ExpressionBodiedPropertyTernary()
    {
        var code = @"
namespace N
{
    using System;

    public sealed class C
    {
        private readonly IDisposable disposable;
        private readonly bool condition;

        public C(IDisposable disposable, bool condition)
        {
            this.disposable = disposable;
            this.condition = condition;
        }

        public IDisposable ↓P => this.condition ? new Disposable() : this.disposable;
    }
}";
        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, DisposableCode, code);
    }

    [Test]
    public static void ExpressionBodiedIndexerTernary()
    {
        var code = @"
namespace N
{
    using System;

    public sealed class C
    {
        private readonly IDisposable disposable;

        public C(IDisposable disposable)
        {
            this.disposable = disposable;
        }

        public IDisposable ↓this[bool b] => b ? new Disposable() : this.disposable;
    }
}";
        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, DisposableCode, code);
    }

    [TestCase("public Stream ↓M(bool b) => b ? this.stream : File.OpenRead(string.Empty);")]
    [TestCase("public Stream ↓M(bool b) => b ? File.OpenRead(string.Empty) : this.stream;")]
    [TestCase("public Stream ↓M(bool b) { if (b) { return this.stream; } return File.OpenRead(string.Empty); }")]
    [TestCase("public Stream ↓M(bool b) => b ? this.P : File.OpenRead(string.Empty);")]
    public static void CachedOwnedMemberAndCreated(string method)
    {
        var code = @"
namespace N
{
    using System;
    using System.IO;

    public sealed class C : IDisposable
    {
        private readonly Stream stream = File.OpenRead(string.Empty);

        public C()
        {
            this.P = File.OpenRead(string.Empty);
        }

        public Stream P { get; }

        public Stream ↓M(bool b) => b ? this.stream : File.OpenRead(string.Empty);

        public void Dispose()
        {
            this.stream.Dispose();
            this.P.Dispose();
        }
    }
}".AssertReplace("public Stream ↓M(bool b) => b ? this.stream : File.OpenRead(string.Empty);", method);
        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
    }

    [TestCase("var stream = File.OpenRead(string.Empty); this.cache = stream; stream = File.OpenRead(string.Empty); return stream;")]
    [TestCase("Stream stream; stream = File.OpenRead(string.Empty); this.cache = stream; stream = File.OpenRead(string.Empty); return stream;")]
    [TestCase("var stream = File.OpenRead(string.Empty); Action a = () => this.cache = stream; return stream;")]
    public static void CreatedLocalNotCachedWhenReturned(string statements)
    {
        var code = @"
namespace N
{
    using System;
    using System.IO;

    public sealed class C : IDisposable
    {
        private Stream? cache;

        public Stream ↓Get(bool b)
        {
            if (b && this.cache is not null)
            {
                return this.cache;
            }

            var stream = File.OpenRead(string.Empty); this.cache = stream; stream = File.OpenRead(string.Empty); return stream;
        }

        public void Dispose() => this.cache?.Dispose();
    }
}".AssertReplace("var stream = File.OpenRead(string.Empty); this.cache = stream; stream = File.OpenRead(string.Empty); return stream;", statements);
        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, code);
    }

    [TestCase("var created = new MemoryStream(); return created;")]
    [TestCase("var created = new MemoryStream(); this.stream = created; created = new MemoryStream(); return created;")]
    public static void CreatedLocalNotCachedInOtherFileOfPartialType(string statements)
    {
        var part1 = @"
namespace N
{
    using System;
    using System.IO;

    public sealed partial class C : IDisposable
    {
        private Stream? stream;

        public Stream ↓M(bool b) => this.Get(b);

        public void Dispose()
        {
            this.stream?.Dispose();
            this.stream = null;
        }
    }
}";

        var part2 = @"
namespace N
{
    using System.IO;

    public sealed partial class C
    {
        private Stream ↓Get(bool b)
        {
            if (b && this.stream is not null)
            {
                return this.stream;
            }

            var created = new MemoryStream(); return created;
        }
    }
}".AssertReplace("var created = new MemoryStream(); return created;", statements);
        RoslynAssert.Diagnostics(Analyzer, ExpectedDiagnostic, part1, part2);
    }
}
