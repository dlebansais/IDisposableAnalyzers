namespace IDisposableAnalyzers.Test;

using Gu.Roslyn.Asserts;
using Microsoft.CodeAnalysis;

// The members of NSubstitute that the tests use, without source the analyzers could read, like those of the real assembly.
internal static class NSubstituteStandIn
{
    internal static readonly MetadataReference Reference = BinaryReference.Compile("""
        #nullable enable
        namespace NSubstitute
        {
            using System;
            using System.Threading.Tasks;

            public static class Substitute
            {
                public static T For<T>()
                    where T : class => throw new NotSupportedException();
            }

            public static class Arg
            {
                public static T Any<T>() => default!;
            }

            public class Received
            {
                public static void InOrder(Action calls)
                {
                }
            }

            public static class SubstituteExtensions
            {
                public static Core.ConfiguredCall Returns<T>(this T value, T returnThis, params T[] returnThese) => new();

                public static Core.ConfiguredCall Returns<T>(this T value, Func<Core.CallInfo, T> returnThis) => new();

                public static Core.ConfiguredCall Returns<T>(this Task<T> value, T returnThis, params T[] returnThese) => new();

                public static Core.ConfiguredCall ReturnsForAnyArgs<T>(this T value, T returnThis, params T[] returnThese) => new();

                public static T Received<T>(this T substitute)
                    where T : class => substitute;

                public static T Received<T>(this T substitute, int requiredNumberOfCalls)
                    where T : class => substitute;

                public static T ReceivedWithAnyArgs<T>(this T substitute)
                    where T : class => substitute;

                public static T DidNotReceive<T>(this T substitute)
                    where T : class => substitute;

                public static T DidNotReceiveWithAnyArgs<T>(this T substitute)
                    where T : class => substitute;

                public static Core.WhenCalled<T> When<T>(this T substitute, Action<T> substituteCall)
                    where T : class => new();
            }
        }

        namespace NSubstitute.Core
        {
            using System;

            public class CallInfo
            {
            }

            public class ConfiguredCall
            {
            }

            public class WhenCalled<T>
            {
                public void Do(Action<CallInfo> callback)
                {
                }
            }
        }

        namespace NSubstitute.ExceptionExtensions
        {
            using System;

            public static class ExceptionExtensions
            {
                public static Core.ConfiguredCall Throws(this object value, Exception ex) => new();
            }
        }

        namespace NSubstitute.ReturnsExtensions
        {
            public static class ReturnsExtensions
            {
                public static Core.ConfiguredCall ReturnsNull<T>(this T value)
                    where T : class? => new();
            }
        }
        """);
}
