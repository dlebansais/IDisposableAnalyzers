namespace IDisposableAnalyzers.Tests.Web.IDISP004DontIgnoreReturnValueOfTypeIDisposableTests;

using System.Linq;

using Gu.Roslyn.Asserts;

using NUnit.Framework;

internal static partial class Valid
{
    // https://github.com/DotNetAnalyzers/IDisposableAnalyzers/issues/535
    // https://github.com/DotNetAnalyzers/IDisposableAnalyzers/issues/586
    [TestCase("object M() => Results.Stream(new MemoryStream(), \"text/plain\");")]
    [TestCase("object M() => Results.File(new MemoryStream(), \"text/plain\");")]
    [TestCase("object M() => TypedResults.Stream(new MemoryStream(), \"text/plain\");")]
    [TestCase("object M() => TypedResults.File(new MemoryStream(), \"text/plain\");")]
    [TestCase("object M() { return this.File(new MemoryStream(), \"text/plain\"); }")]
    [TestCase("object M() => new FileStreamResult(new MemoryStream(), \"text/plain\");")]
    public static void FileResult(string method)
    {
        var code = """
            namespace N
            {
                using System.IO;
                using Microsoft.AspNetCore.Http;
                using Microsoft.AspNetCore.Mvc;

                public class C : ControllerBase
                {
                    public static readonly string? Text = typeof(Results).Name;

                    public METHOD
                }
            }
            """.AssertReplace("METHOD", method);
        RoslynAssert.Valid(Analyzer, code);
    }

    // https://github.com/DotNetAnalyzers/IDisposableAnalyzers/issues/573
    [Test]
    public static void GetDbConnectionOfEntityFrameworkCore()
    {
        var extensions = """
            namespace Microsoft.EntityFrameworkCore
            {
                using System.Data.Common;
                using Microsoft.EntityFrameworkCore.Infrastructure;

                public static class RelationalDatabaseFacadeExtensions
                {
                    public static DbConnection GetDbConnection(this DatabaseFacade databaseFacade) => databaseFacade.Connection;
                }
            }

            namespace Microsoft.EntityFrameworkCore.Infrastructure
            {
                using System.Data.Common;

                public class DatabaseFacade
                {
                    public DatabaseFacade(DbConnection connection)
                    {
                        this.Connection = connection;
                    }

                    internal DbConnection Connection { get; }
                }
            }
            """;

        var code = """
            namespace N
            {
                using Microsoft.EntityFrameworkCore;
                using Microsoft.EntityFrameworkCore.Infrastructure;

                public static class C
                {
                    public static string M(DatabaseFacade database) => database.GetDbConnection().ConnectionString;
                }
            }
            """;
        var settings = Settings.Default.WithMetadataReferences(x => x.Append(BinaryReference.Compile(extensions)));
        RoslynAssert.Valid(Analyzer, code, settings: settings);
    }
}
