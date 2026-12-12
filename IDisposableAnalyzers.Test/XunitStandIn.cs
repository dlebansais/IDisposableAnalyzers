namespace IDisposableAnalyzers.Test;

using Gu.Roslyn.Asserts;
using Microsoft.CodeAnalysis;

// The members of xUnit that the tests use, as binary references like those of the real assemblies.
internal static class XunitStandIn
{
    // In version 2, DisposeAsync is a member of IAsyncLifetime and returns a Task.
    internal static readonly MetadataReference Version2 = BinaryReference.Compile("""
        namespace Xunit
        {
            using System;
            using System.Threading.Tasks;

            [AttributeUsage(AttributeTargets.Method)]
            public class FactAttribute : Attribute
            {
            }

            public interface IAsyncLifetime
            {
                Task InitializeAsync();

                Task DisposeAsync();
            }
        }
        """);

    internal static readonly MetadataReference Version3 = BinaryReference.Compile("""
        namespace Xunit
        {
            using System;
            using System.Threading.Tasks;

            [AttributeUsage(AttributeTargets.Method)]
            public class FactAttribute : Attribute
            {
            }

            public interface IAsyncLifetime : IAsyncDisposable
            {
                ValueTask InitializeAsync();
            }
        }
        """);
}
