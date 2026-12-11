namespace IDisposableAnalyzers.Test.OwnershipTransferTests;

using System.Linq;

// The types of the AddonTest sample of the first version of the feature, in a library or in the project.
internal static class Code
{
    internal const string Types = """
        namespace N
        {
            using System;

            public sealed class A : IDisposable
            {
                public void Dispose() { }
            }

            public sealed class B : IDisposable
            {
                private readonly A a;

                public B(A a)
                {
                    this.a = a;
                }

                public void Dispose() => this.a.Dispose();
            }

            public sealed class D : IDisposable
            {
                private A? a;

                public void Init(A a) => this.a = a;

                public void Dispose() => this.a?.Dispose();
            }

            public static class Ext
            {
                public static void CallInit(this D d, A a) => d.Init(a);
            }

            public sealed class G<T> : IDisposable
            {
                private readonly A a;

                public G(A a, T value)
                {
                    this.a = a;
                    _ = value;
                }

                public void Dispose() => this.a.Dispose();
            }
        }

        """;

    internal const string Callers = """
        namespace M
        {
            using System;
            using N;

            public static class Helper
            {
                public static IDisposable CreateB()
                {
                    A a = new();
                    B b = new(a);
                    return b;
                }

                public static IDisposable CreateD()
                {
                    A a = new();
                    D d = new();
                    d.Init(a);
                    return d;
                }

                public static IDisposable CreateDExt()
                {
                    A a = new();
                    D d = new();
                    d.CallInit(a);
                    return d;
                }

                public static IDisposable CreateG()
                {
                    A a = new();
                    G<int> g = new(a, 1);
                    return g;
                }
            }
        }
        """;

    internal static string Configuration(string assembly, params string[] entries) => Configuration(string.Join(",\n", entries.Select(x => Entry(x, assembly))));

    internal static string Configuration(string options) => $$"""
        {
          "ownership_transfer_options": [
        {{options}}
          ]
        }
        """;

    // An entry written as "parameter|symbol|type|namespace".
    internal static string Entry(string entry, string assembly)
    {
        var parts = entry.Split('|');
        return $$"""
                {
                  "parameter": {{parts[0]}},
                  "symbol": "{{parts[1]}}",
                  "type": "{{parts[2]}}",
                  "namespace": "{{parts[3]}}",
                  "assembly": "{{assembly}}"
                }
            """;
    }
}
