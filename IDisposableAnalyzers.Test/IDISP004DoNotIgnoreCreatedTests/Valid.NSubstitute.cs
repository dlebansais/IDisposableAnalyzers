namespace IDisposableAnalyzers.Test.IDISP004DoNotIgnoreCreatedTests;

using System.Linq;
using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Valid
{
    private const string SubstitutedFactory = """
        namespace N
        {
            using System;
            using System.IO;
            using System.Threading.Tasks;

            public interface IFactory
            {
                Stream Create();

                Stream CreateNamed(string name);

                Task<Stream> CreateAsync();

                Stream? OpenOrNull();

                IFactoryOwner CreateOwner();
            }

            public interface IFactoryOwner : IDisposable
            {
                int Count { get; }

                Stream Create();
            }
        }
        """;

    [TestCase("factory.Create().Returns(stream)")]
    [TestCase("factory.Create().Returns(_ => stream)")]
    [TestCase("(factory.Create()).Returns(stream)")]
    [TestCase("SubstituteExtensions.Returns(factory.Create(), stream)")]
    [TestCase("factory.CreateNamed(Arg.Any<string>()).Returns(stream)")]
    [TestCase("factory.CreateNamed(string.Empty).ReturnsForAnyArgs(stream)")]
    [TestCase("factory.CreateAsync().Returns(stream)")]
    [TestCase("factory.OpenOrNull()!.Returns(stream)")]
    [TestCase("factory.OpenOrNull().Returns((Stream?)null)")]
    [TestCase("factory.OpenOrNull().ReturnsNull()")]
    [TestCase("factory.Create().Throws(new InvalidOperationException())")]
    [TestCase("factory.CreateOwner().Create().Returns(stream)")]
    [TestCase("factory.CreateOwner().Count.Returns(1)")]
    [TestCase("connection.CreateCommand().Returns(command)")]
    [TestCase("connection.CreateCommand().ExecuteReader().Returns(reader)")]
    public static void SetupOfNSubstitute(string expression)
    {
        ValidWithNSubstitute(expression);
    }

    [TestCase("factory.Received().Create()")]
    [TestCase("factory.Received(1).Create()")]
    [TestCase("_ = factory.Received(1).Create()")]
    [TestCase("factory.Received(1).CreateNamed(Arg.Any<string>())")]
    [TestCase("factory.ReceivedWithAnyArgs().CreateNamed(string.Empty)")]
    [TestCase("factory.DidNotReceive().Create()")]
    [TestCase("factory.DidNotReceiveWithAnyArgs().CreateNamed(string.Empty)")]
    [TestCase("SubstituteExtensions.Received(factory).Create()")]
    [TestCase("await factory.Received().CreateAsync()")]
    [TestCase("await factory.Received().CreateAsync().ConfigureAwait(false)")]
    [TestCase("factory.Received().CreateOwner().Create()")]
    [TestCase("factory.CreateOwner().Received().Create()")]
    [TestCase("connection.Received(1).CreateCommand()")]
    [TestCase("Received.InOrder(() => factory.Create())")]
    [TestCase("Received.InOrder(() => { factory.Create(); connection.CreateCommand(); })")]
    [TestCase("factory.When(x => x.Create()).Do(_ => { })")]
    [TestCase("factory.When(x => { x.Create(); }).Do(_ => { })")]
    public static void CheckOfNSubstitute(string expression)
    {
        ValidWithNSubstitute(expression);
    }

    private static void ValidWithNSubstitute(string expression)
    {
        var code = """
            namespace N
            {
                using System;
                using System.Data;
                using System.IO;
                using System.Threading.Tasks;
                using NSubstitute;
                using NSubstitute.ExceptionExtensions;
                using NSubstitute.ReturnsExtensions;

                public static class C
                {
                    public static readonly Type[] Types = [typeof(Arg), typeof(ExceptionExtensions), typeof(ReturnsExtensions), typeof(InvalidOperationException)];

                    public static async Task M(IFactory factory, IDbConnection connection, Stream stream, IDbCommand command, IDataReader reader)
                    {
                        await Task.Yield();
                        EXPRESSION;
                    }
                }
            }
            """.AssertReplace("EXPRESSION", expression);
        var settings = Settings.Default.WithMetadataReferences(x => x.Append(NSubstituteStandIn.Reference));
        RoslynAssert.Valid(Analyzer, [SubstitutedFactory, code], settings: settings);
    }
}
