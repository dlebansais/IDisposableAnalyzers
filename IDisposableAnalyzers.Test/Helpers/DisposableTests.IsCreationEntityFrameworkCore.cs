namespace IDisposableAnalyzers.Test.Helpers;

using System.Linq;
using System.Threading;
using Gu.Roslyn.Asserts;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using NUnit.Framework;

internal static partial class DisposableTests
{
    internal static class IsCreationEntityFrameworkCore
    {
        private static readonly MetadataReference Library = BinaryReference.Compile("""
            namespace Microsoft.EntityFrameworkCore.Storage
            {
                using System;
                using System.Data.Common;

                public interface IDbContextTransaction : IDisposable
                {
                }

                public static class DbContextTransactionExtensions
                {
                    public static DbTransaction GetDbTransaction(this IDbContextTransaction dbContextTransaction) => throw new NotSupportedException();
                }

                public static class OtherExtensions
                {
                    public static DbTransaction GetDbTransaction(this DbConnection connection) => connection.BeginTransaction();
                }
            }
            """);

        [TestCase("transaction.GetDbTransaction()",                                 false)]
        [TestCase("DbContextTransactionExtensions.GetDbTransaction(transaction)",   false)]
        [TestCase("current?.GetDbTransaction()",                                    false)]
        [TestCase("current!.GetDbTransaction()",                                    false)]
        [TestCase("connection.GetDbTransaction()",                                  true)]
        [TestCase("connection.BeginTransaction()",                                  true)]
        public static void DbTransaction(string expression, bool expected)
        {
            var code = """
                #nullable enable
                namespace N
                {
                    using System.Data.Common;
                    using Microsoft.EntityFrameworkCore.Storage;

                    class C
                    {
                        static void M(IDbContextTransaction transaction, IDbContextTransaction? current, DbConnection connection)
                        {
                            var value = EXPRESSION;
                        }
                    }
                }
                """.AssertReplace("EXPRESSION", expression);
            var syntaxTree = CSharpSyntaxTree.ParseText(code);
            var compilation = CSharpCompilation.Create("test", new[] { syntaxTree }, Settings.Default.MetadataReferences.Append(Library), new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
            var semanticModel = compilation.GetSemanticModel(syntaxTree);
            var value = syntaxTree.FindEqualsValueClause("= " + expression).Value;
            using var scope = Assert.EnterMultipleScope();
            Assert.That(compilation.GetDiagnostics().Where(x => x.Severity == DiagnosticSeverity.Error), Is.Empty);
            Assert.That(Disposable.IsCreation(value, semanticModel, CancellationToken.None), Is.EqualTo(expected));
        }
    }
}
