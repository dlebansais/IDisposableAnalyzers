namespace IDisposableAnalyzers.Test;

using System;
using System.Collections.Generic;
using System.Linq;
using Gu.Roslyn.Asserts;
using Microsoft.CodeAnalysis.Diagnostics;
using NUnit.Framework;

// C# 14 instance increment and decrement operators change the operand in place, like an instance compound assignment operator.
internal static class InstanceIncrementOperator
{
    private static readonly IReadOnlyList<DiagnosticAnalyzer> AllAnalyzers =
        typeof(AnalyzerCategory)
            .Assembly
            .GetTypes()
            .Where(t => !t.IsAbstract && typeof(DiagnosticAnalyzer).IsAssignableFrom(t))
            .Select(t => (DiagnosticAnalyzer)Activator.CreateInstance(t))
            .ToArray();

    private const string Counter = """
        namespace N;

        using System;

        public sealed class Counter : IDisposable
        {
            public int Value { get; private set; }

            public void operator ++() => this.Value++;

            public void operator --() => this.Value--;

            public void Dispose()
            {
            }
        }
        """;

    private const string StaticCounter = """
        namespace N;

        using System;

        public sealed class Counter : IDisposable
        {
            public int Value { get; private set; }

            public static Counter operator ++(Counter counter) => counter;

            public void Dispose()
            {
            }
        }
        """;

    [TestCase("this.counter++;")]
    [TestCase("++this.counter;")]
    [TestCase("this.counter--;")]
    [TestCase("counter++;")]
    public static void CreatedField(string statement)
    {
        var code = """
            namespace N;

            using System;

            public sealed class C : IDisposable
            {
                private Counter counter = new();

                public void M()
                {
                    this.counter++;
                }

                public void Dispose() => this.counter.Dispose();
            }
            """.AssertReplace("this.counter++;", statement);

        foreach (var analyzer in AllAnalyzers)
        {
            RoslynAssert.Valid(analyzer, Counter, code);
        }
    }

    [TestCase("this.counter++;")]
    [TestCase("++this.counter;")]
    public static void InjectedField(string statement)
    {
        var code = """
            namespace N;

            public sealed class C
            {
                private Counter counter;

                public C(Counter counter)
                {
                    this.counter = counter;
                }

                public void M()
                {
                    this.counter++;
                }
            }
            """.AssertReplace("this.counter++;", statement);

        foreach (var analyzer in AllAnalyzers)
        {
            RoslynAssert.Valid(analyzer, Counter, code);
        }
    }

    [TestCase("counter++;")]
    [TestCase("++counter;")]
    public static void LocalDisposed(string statement)
    {
        var code = """
            namespace N;

            public static class C
            {
                public static int M()
                {
                    var counter = new Counter();
                    counter++;
                    var value = counter.Value;
                    counter.Dispose();
                    return value;
                }
            }
            """.AssertReplace("counter++;", statement);

        foreach (var analyzer in AllAnalyzers)
        {
            RoslynAssert.Valid(analyzer, Counter, code);
        }
    }

    [Test]
    public static void ParameterIncremented()
    {
        var code = """
            namespace N;

            public static class C
            {
                public static void M(Counter counter)
                {
                    counter++;
                }
            }
            """;

        foreach (var analyzer in AllAnalyzers)
        {
            RoslynAssert.Valid(analyzer, Counter, code);
        }
    }

    [Test]
    public static void StaticOperatorReturningOperandOnField()
    {
        var code = """
            namespace N;

            using System;

            public sealed class C : IDisposable
            {
                private Counter counter = new();

                public void M()
                {
                    this.counter++;
                }

                public void Dispose() => this.counter.Dispose();
            }
            """;

        foreach (var analyzer in AllAnalyzers)
        {
            RoslynAssert.Valid(analyzer, StaticCounter, code);
        }
    }

    [Test]
    public static void LocalNotDisposed()
    {
        var code = """
            namespace N;

            public static class C
            {
                public static int M()
                {
                    ↓var counter = new Counter();
                    counter++;
                    return counter.Value;
                }
            }
            """;

        RoslynAssert.Diagnostics(new LocalDeclarationAnalyzer(), ExpectedDiagnostic.Create(Descriptors.IDISP001DisposeCreated), Counter, code);
    }

    [Test]
    public static void IncrementedAfterDispose()
    {
        var code = """
            namespace N;

            public static class C
            {
                public static void M()
                {
                    var counter = new Counter();
                    counter.Dispose();
                    ↓counter++;
                }
            }
            """;

        RoslynAssert.Diagnostics(new DisposeCallAnalyzer(), ExpectedDiagnostic.Create(Descriptors.IDISP016DoNotUseDisposedInstance), Counter, code);
    }
}
