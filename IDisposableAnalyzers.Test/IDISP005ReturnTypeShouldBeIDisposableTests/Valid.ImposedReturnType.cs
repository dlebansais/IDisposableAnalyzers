namespace IDisposableAnalyzers.Test.IDISP005ReturnTypeShouldBeIDisposableTests;

using System;
using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid
{
    internal static class ImposedReturnType
    {
        [TestCase("public object Clone() => new C();")]
        [TestCase("object ICloneable.Clone() => new C();")]
        [TestCase("public object Clone() { return new C(); }")]
        public static void InterfaceMethod(string member)
        {
            var code = @"
namespace N
{
    using System;

    public sealed class C : IDisposable, ICloneable
    {
        public object Clone() => new C();

        public void Dispose()
        {
        }
    }
}".AssertReplace("public object Clone() => new C();", member);
            RoslynAssert.Valid(Analyzer, Descriptor, code);
        }

        [TestCase("public object Value => new C();")]
        [TestCase("object I.Value => new C();")]
        [TestCase("public object Value { get { return new C(); } }")]
        public static void InterfaceProperty(string member)
        {
            var code = @"
namespace N
{
    using System;

    public interface I
    {
        object Value { get; }
    }

    public sealed class C : IDisposable, I
    {
        public object Value => new C();

        public void Dispose()
        {
        }
    }
}".AssertReplace("public object Value => new C();", member);
            RoslynAssert.Valid(Analyzer, Descriptor, code);
        }

        [TestCase("public override object Create() => new C();")]
        [TestCase("public override object Value => new C();")]
        public static void Override(string member)
        {
            var code = @"
namespace N
{
    using System;

    public abstract class Base
    {
        public abstract object Create();

        public abstract object Value { get; }
    }

    public sealed class C : Base, IDisposable
    {
        public override object Create() => new object();

        public override object Value => new object();

        public void Dispose()
        {
        }
    }
}".AssertReplace(member.Replace("new C()", "new object()", StringComparison.Ordinal), member);
            RoslynAssert.Valid(Analyzer, Descriptor, code);
        }
    }
}
