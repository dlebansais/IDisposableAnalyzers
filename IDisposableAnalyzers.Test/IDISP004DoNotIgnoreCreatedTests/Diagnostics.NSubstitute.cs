namespace IDisposableAnalyzers.Test.IDISP004DoNotIgnoreCreatedTests;

using System.Linq;
using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class Diagnostics
{
    [TestCase("↓factory.Create()")]
    [TestCase("↓factory.Create().ToString()")]
    [TestCase("factory.Received().Use(↓factory.Create())")]
    [TestCase("factory.Create().Returns(_ => { ↓File.OpenRead(string.Empty); return stream; })")]
    [TestCase("factory.Create().Returns(_ => { ↓factory.Create(); return stream; })")]
    [TestCase("Received.InOrder(() => { ↓File.OpenRead(string.Empty); })")]
    [TestCase("↓factory.Create().Returns()")]
    [TestCase("↓factory.Received(string.Empty).Create()")]
    public static void NotSetupOrCheckOfNSubstitute(string expression)
    {
        var factory = """
            namespace N
            {
                using System.IO;

                public interface IFactory
                {
                    Stream Create();

                    void Use(Stream stream);
                }

                public static class Extensions
                {
                    public static int Returns(this Stream stream) => stream.ReadByte();

                    public static IFactory Received(this IFactory factory, string text) => text.Length == 0 ? factory : factory;
                }
            }
            """;

        var code = """
            namespace N
            {
                using System.IO;
                using NSubstitute;

                public static class C
                {
                    public static readonly System.Type Type = typeof(Received);

                    public static void M(IFactory factory, Stream stream)
                    {
                        stream.ReadByte();
                        EXPRESSION;
                    }
                }
            }
            """.AssertReplace("EXPRESSION", expression);
        var settings = Settings.Default.WithMetadataReferences(x => x.Append(NSubstituteStandIn.Reference));
        RoslynAssert.Diagnostics(new CreationAnalyzer(), ExpectedDiagnostic.Create(Descriptors.IDISP004DoNotIgnoreCreated), [factory, code], settings: settings);
    }
}
