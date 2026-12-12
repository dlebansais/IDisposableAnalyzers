namespace IDisposableAnalyzers.Test.IDISP004DoNotIgnoreCreatedTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid
{
    private const string FactoryTypes = """
        namespace N
        {
            using System;
            using System.Threading.Tasks;

            public interface IFactory
            {
                IDisposable Get();

                IDisposable GetOrCreate();

                IDisposable Find(int i);

                IDisposable CreatedLast();

                Task<IDisposable> GetAsync();
            }

            public abstract class FactoryBase
            {
                public abstract IDisposable Get();
            }
        }
        """;

    [TestCase("IFactory factory", "Use(factory.Get())")]
    [TestCase("IFactory factory", "Use(factory.GetOrCreate())")]
    [TestCase("IFactory factory", "Use(factory.Find(1))")]
    [TestCase("IFactory factory", "Use(factory.CreatedLast())")]
    [TestCase("IFactory factory", "Use(await factory.GetAsync())")]
    [TestCase("IFactory factory", "(await Task.WhenAll(factory.GetAsync(), factory.GetAsync())).Length")]
    [TestCase("FactoryBase factory", "Use(factory.Get())")]
    public static void ArgumentFromMethodWithoutBodyNotNamedAsCreating(string parameter, string expression)
    {
        var code = """
            namespace N
            {
                using System;
                using System.Threading.Tasks;

                public class C
                {
                    public async Task<int> M(IFactory factory)
                    {
                        await Task.Yield();
                        return EXPRESSION;
                    }

                    private static int Use(IDisposable disposable) => disposable.GetHashCode();
                }
            }
            """.AssertReplace("IFactory factory", parameter).AssertReplace("EXPRESSION", expression);
        RoslynAssert.Valid(Analyzer, FactoryTypes, code);
    }

    [Test]
    public static void BaseConstructorArgumentFromMethodWithoutBodyNotNamedAsCreating()
    {
        var code = """
            namespace N
            {
                using System;

                public class BaseClass
                {
                    public BaseClass(IDisposable disposable)
                    {
                        this.Text = disposable.ToString();
                    }

                    public string? Text { get; }
                }

                public class C : BaseClass
                {
                    public C(IFactory factory)
                        : base(factory.Get())
                    {
                    }
                }
            }
            """;
        RoslynAssert.Valid(Analyzer, FactoryTypes, code);
    }
}
